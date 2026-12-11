using System.Collections.Concurrent;
using IgniteUI.Blazor.GridLite.IntegrationTests.Infrastructure;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace IgniteUI.Blazor.GridLite.IntegrationTests;

/// <summary>
/// Browser checks over the PublishSmoke app's trimmed publish output — the runtime gate for
/// behavior the trim analyzer cannot verify: suppression justifications and annotations that only
/// hold if ILLink honors them, which trim silently when they stop holding. Mirrors the checklist in
/// <c>tests/IgniteUI.Blazor.GridLite.PublishSmoke/README.md</c>.
/// </summary>
// One fixture per library TFM: each target is trimmed separately, so each publish output is checked.
[TestFixture("net10.0")]
[TestFixture("net11.0")]
[Parallelizable(ParallelScope.Self)]
[Category("TrimmedPublish")]
public class TrimmedPublishSmokeTest(string tfm) : BrowserTest
{
    private TrimmedPublishServer server = null!;

    // Filled from Playwright's dispatcher thread while the test thread may be reading.
    private IBrowserContext context = null!;
    private IPage page = null!;
    private ILocator grid = null!;
    private ConcurrentQueue<string> pageErrors = null!;
    private ConcurrentQueue<string> failedRequests = null!;

    [OneTimeSetUp]
    public async Task StartServer() => server = await TrimmedPublishServer.StartAsync(tfm);

    [OneTimeTearDown]
    public async Task StopServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [SetUp]
    public async Task LoadApp()
    {
        pageErrors = new();
        failedRequests = new();

        context = await NewContext(new BrowserNewContextOptions { BaseURL = server.BaseUrl });
        page = await context.NewPageAsync();
        page.Console += (_, message) =>
        {
            // Resource-load failures land in failedRequests with the URL (and the favicon
            // exclusion); the console duplicate carries neither.
            if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource"))
            {
                pageErrors.Enqueue(message.Text);
            }
        };
        page.PageError += (_, error) => pageErrors.Enqueue(error);
        page.Response += (_, response) =>
        {
            if (response.Status >= 400 && !response.Url.EndsWith("favicon.ico"))
            {
                failedRequests.Enqueue($"{response.Status} {response.Url}");
            }
        };

        // Records rows that arrive through JSON (the renderGrid/updateGrid config's data).
        await page.AddInitScriptAsync(@"
            window.jsonRows = [];
            const parse = JSON.parse;
            JSON.parse = function (...args) {
                const value = parse.apply(this, args);
                if (Array.isArray(value?.data)) window.jsonRows.push(...value.data);
                return value;
            };");

        await page.GotoAsync("/", new() { WaitUntil = WaitUntilState.NetworkIdle });
        grid = page.Locator("igc-grid-lite:not(.flat-grid, .json-grid)");
        // The rows land through interop after the element upgrades.
        await page.WaitForFunctionAsync("() => document.querySelector('igc-grid-lite')?.dataView?.length === 3",
            null, new() { Timeout = 30000 });
        await page.WaitForFunctionAsync("() => document.querySelector('.flat-grid')?.data?.length === 2");
        await page.WaitForFunctionAsync("() => document.querySelector('.json-grid')?.data?.length === 1");
    }

    [TearDown]
    public async Task CloseContext()
    {
        if (context is not null)
        {
            await context.CloseAsync();
        }
    }

    /// <summary>
    /// The item type carries no attribute, so its values reach the grid only if ILLink honors the
    /// grid's annotation on <c>TItem</c>; the nested type's values only if it honors the app's
    /// <c>DynamicDependency</c>. Either failing renders empty cells, with no error.
    /// </summary>
    [Test]
    public async Task Data_KeepsItemAndNestedTypeProperties()
    {
        await Expect(grid.GetByText("Beta", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(grid.GetByText("12.5", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(grid.GetByText("B-2", new() { Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>
    /// Item types of supported properties go as columns, not JSON, and arrive as the rows JSON would give: a null key
    /// left out, dates as System.Text.Json's text, enums as numbers, nested objects, collections and JSON text rebuilt.
    /// </summary>
    [Test]
    public async Task SupportedTypes_ArriveAsColumns_WithJsonRows()
    {
        var flat = await page.EvaluateAsync<string>("() => JSON.stringify(document.querySelector('.flat-grid').data)");
        var nested = await grid.EvaluateAsync<string>("grid => JSON.stringify(grid.data[1])");
        var viaJson = await page.EvaluateAsync<bool>("() => window.jsonRows.some(row => 'Added' in row || 'Detail' in row)");

        Assert.Multiple(() =>
        {
            Assert.That(flat, Is.EqualTo(
                "[{\"Name\":\"Delta\",\"Price\":5,\"Stock\":3,\"Active\":true,\"Added\":\"2026-01-15T00:00:00\",\"Level\":5,\"Tags\":[\"new\",\"sale\"],"
                + "\"Skills\":[{\"Name\":\"C#\",\"Level\":3},null],\"Counts\":{\"a\":1,\"b\":2}},"
                + "{\"Name\":\"Ünïcode 😀\",\"Price\":12.5,\"Active\":false,\"Added\":\"2026-01-15T10:30:00.5\",\"Level\":0}]"));
            Assert.That(nested, Is.EqualTo("{\"Name\":\"Beta\",\"Price\":12.5,\"Detail\":{\"Code\":\"B-2\"}}"));
            Assert.That(viaJson, Is.False, "Rows went through JSON instead of the columnar call.");
        });
    }

    /// <summary>A type the columnar path cannot encode still arrives through JSON.</summary>
    [Test]
    public async Task UnsupportedType_ArrivesAsJson()
    {
        var rows = await page.EvaluateAsync<string>("() => JSON.stringify(document.querySelector('.json-grid').data)");
        var viaJson = await page.EvaluateAsync<bool>("() => window.jsonRows.some(row => 'Key' in row)");

        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.EqualTo("[{\"Name\":\"Keyed\",\"Key\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"Level\":\"High\"}]"));
            Assert.That(viaJson, Is.True, "The rows did not go through JSON.");
        });
    }

    /// <summary>
    /// A header sort click raises the grid's <c>sorted</c> event, whose detail must deserialize through the
    /// source-generated context and reach the app's callback through the kept <c>[JSInvokable]</c> handler.
    /// </summary>
    [Test]
    public async Task HeaderSortClick_RaisesSortedCallback()
    {
        // grid-lite sorts from the header's sort action, not from its title.
        await grid.Locator("igc-grid-lite-header", new() { HasText = "Name" }).Locator("[part~='action']").ClickAsync();

        await Expect(page.Locator("#sorted-result")).ToHaveTextAsync("Name Ascending");
    }

    /// <summary>
    /// The numeric search term is written by its runtime type through the reflection-based serializer;
    /// a value it cannot write fails the call, and a wrong shape filters nothing.
    /// </summary>
    [Test]
    public async Task FilterAsync_WithNumericSearchTerm_FiltersRows()
    {
        await page.Locator("#filter-button").ClickAsync();

        await page.WaitForFunctionAsync("() => document.querySelector('igc-grid-lite').dataView.length === 2");
    }

    /// <summary>
    /// The filter row raises <c>filtered</c> with grid-lite's operand object as the condition; dispatched
    /// directly here in that shape, since driving the filter row adds nothing trim-specific.
    /// </summary>
    [Test]
    public async Task FilteredEvent_RaisesFilteredCallback()
    {
        await grid.EvaluateAsync(
            @"grid => grid.dispatchEvent(new CustomEvent('filtered', {
                  detail: { key: 'Price', state: [{ key: 'Price', condition: { name: 'greaterThan' }, searchTerm: 10 }] }
              }))");

        await Expect(page.Locator("#filtered-result")).ToHaveTextAsync("Price: 1 expression(s)");
    }

    [Test]
    public void CleanLoad_NoErrorsOrFailedRequests()
    {
        Assert.Multiple(() =>
        {
            Assert.That(pageErrors, Is.Empty, "Console/page errors during the trimmed app load.");
            Assert.That(failedRequests, Is.Empty, "Failed requests during the trimmed app load.");
        });
    }
}
