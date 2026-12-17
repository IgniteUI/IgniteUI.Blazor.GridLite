using IgniteUI.Blazor.GridLite.IntegrationTests.Infrastructure;
using Microsoft.Playwright;

namespace IgniteUI.Blazor.GridLite.IntegrationTests;

/// <summary>
/// The <c>*Script</c> parameters on the TestBed's <c>/scripts</c> page. Its scripts come from the TestBed's
/// <c>wwwroot/grid-scripts.js</c> (through <c>api.js</c>) and <c>wwwroot/foreign-store.js</c> (straight into the shared store).
/// </summary>
public class ScriptParameterTests : BlazorPageTest<Program>
{
    private const string ApiPath = "_content/IgniteUI.Blazor.GridLite/api.js";

    private ILocator grid = null!;

    private async Task OpenScriptsPageAsync(string page = "scripts")
    {
        await Page.GotoAsync(Host.ServerAddress + page);
        grid = Page.Locator("igc-grid-lite");
        await Expect(grid.GetByText("Chang", new() { Exact = true })).ToBeVisibleAsync();
    }

    private Task<string> ProductNamesAsync()
        => grid.EvaluateAsync<string>("grid => grid.dataView.slice(0, 4).map(row => row.ProductName).join(', ')");

    // The data pipeline is async, so the view is polled.
    private async Task AssertProductNamesAsync(string expected)
    {
        var names = await ProductNamesAsync();
        for (var attempt = 0; attempt < 50 && names != expected; attempt++)
        {
            await Task.Delay(100);
            names = await ProductNamesAsync();
        }

        Assert.That(names, Is.EqualTo(expected));
    }

    private ILocator SortAction(string headerText)
        => grid.Locator("igc-grid-lite-header", new() { HasText = headerText }).Locator("[part~='action']");

    [Test]
    public async Task CellTemplateScript_RendersCells()
    {
        await OpenScriptsPageAsync();

        await Expect(grid.Locator(".product-cell", new() { HasText = "Chai" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task HeaderTemplateScript_RendersHeader()
    {
        await OpenScriptsPageAsync();

        await Expect(grid.Locator(".price-header")).ToHaveTextAsync("Price (USD)");
    }

    [Test]
    public async Task ClearingCellTemplateScript_RestoresDefaultCells()
    {
        await OpenScriptsPageAsync();
        await Expect(grid.Locator(".product-cell").First).ToBeVisibleAsync();

        await Page.Locator("#clear-cell-template").ClickAsync();

        await Expect(grid.Locator(".product-cell")).ToHaveCountAsync(0);
        await Expect(grid.GetByText("Chai", new() { Exact = true })).ToBeVisibleAsync();
    }

    // The script cancels UnitPrice only; the .NET callback is raised for both.
    [Test]
    public async Task SortingScript_CancelsSort_AndDotNetCallbackStillRuns()
    {
        await OpenScriptsPageAsync();

        await SortAction("Price (USD)").ClickAsync();
        await SortAction("Product Name").ClickAsync();

        await Expect(Page.Locator("#sorting-log")).ToHaveTextAsync("UnitPrice, ProductName");
        var sortedKeys = await grid.EvaluateAsync<string>("grid => grid.sortingExpressions.map(e => e.key).join(', ')");
        Assert.That(sortedKeys, Is.EqualTo("ProductName"));
    }

    [Test]
    public async Task SortedScript_And_FilteredScript_HandleTheirEvents()
    {
        await OpenScriptsPageAsync();

        await SortAction("Product Name").ClickAsync();
        await Expect(Page.Locator("body")).ToHaveAttributeAsync("data-last-event", "sorted ProductName");

        await grid.EvaluateAsync(
            "grid => grid.dispatchEvent(new CustomEvent('filtered', { detail: { key: 'ProductID', state: [] } }))");
        await Expect(Page.Locator("body")).ToHaveAttributeAsync("data-last-event", "filtered ProductID");
    }

    // By name, Aniseed Syrup sorts first; by length, Chai does, and Chef Antons Gumbo Mix moves from fifth to fourth.
    [Test]
    public async Task SortComparerScript_OrdersByComparer()
    {
        await OpenScriptsPageAsync();

        await SortAction("Product Name").ClickAsync();

        await Expect(Page.Locator("#sorting-log")).ToHaveTextAsync("ProductName");
        await AssertProductNamesAsync("Chai, Chang, Aniseed Syrup, Chef Antons Gumbo Mix");
    }

    [Test]
    public async Task SortComparerScript_OrdersTheInitialSort()
    {
        await OpenScriptsPageAsync("scripts-sorted");

        await AssertProductNamesAsync("Chai, Chang, Aniseed Syrup, Chef Antons Gumbo Mix");
    }

    // grid-lite raises filtering only from its filter row, so the event is dispatched in that shape.
    [Test]
    public async Task FilteringScript_CancelsFilter_AndDotNetCallbackStillRuns()
    {
        await OpenScriptsPageAsync();

        var notCancelled = await grid.EvaluateAsync<string>(
            @"grid => ['ProductID', 'ProductName'].map(key => grid.dispatchEvent(new CustomEvent('filtering', {
                  cancelable: true,
                  detail: { key, expressions: [{ key, condition: 'equals', searchTerm: 'x' }], type: 'add' }
              }))).join(', ')");

        Assert.That(notCancelled, Is.EqualTo("false, true"));
        await Expect(Page.Locator("#filtering-log")).ToHaveTextAsync("ProductID, ProductName");
    }

    [Test]
    public async Task CellTemplateScript_RegisteredLater_AppliesOnRegistration()
    {
        await OpenScriptsPageAsync();
        await Expect(grid.Locator(".late-cell")).ToHaveCountAsync(0);

        await Page.EvaluateAsync(
            @"async path => {
                  const { registerScript, html } = await import(path);
                  registerScript('testbed.lateCell', ({ value }) => html`<span class=""late-cell"">${value}</span>`);
              }",
            "/" + ApiPath);

        await Expect(grid.Locator(".late-cell", new() { HasText = "39" })).ToBeVisibleAsync();
    }

    // foreign-store.js registers foreign.idHeader as a factory (shouldCall) before GridLite's scripts load.
    [Test]
    public async Task ScriptInGlobalStore_FromAnotherPackage_IsUsedByGrid()
    {
        await OpenScriptsPageAsync();

        await Expect(grid.GetByText("#ID", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Test]
    public async Task RegisterScript_WritesToGlobalStore_AndRaisesRegistered()
    {
        await OpenScriptsPageAsync();

        var result = await Page.EvaluateAsync<string>(
            @"async path => {
                  const { registerScript } = await import(path);
                  const store = globalThis[Symbol.for('igniteui.blazor.scripts.v1')];
                  let registered;
                  store.events.addEventListener('registered', e => registered = e.detail, { once: true });
                  const func = () => 'shared';
                  registerScript('testbed.shared', func);
                  const record = store.scripts.get('testbed.shared');
                  return `${record.func === func} ${record.shouldCall} ${registered}`;
              }",
            "/" + ApiPath);

        Assert.That(result, Is.EqualTo("true false testbed.shared"));
    }

    // The grid's bundle defines igc-icon; api.js is a separate entry.
    [Test]
    public async Task IconRegisteredThroughApi_RendersInTheGridBundlesIcons()
    {
        await OpenScriptsPageAsync();

        var result = await Page.EvaluateAsync<string>(
            @"async path => {
                  const { registerIconFromText, setIconRef } = await import(path);
                  // Not awaited: both register synchronously and return a Promise, as Lite's api.js does.
                  const returned = [
                      registerIconFromText('probe', '<svg viewBox=""0 0 24 24""><path id=""probe-path"" d=""M0 0h24v24H0z""/></svg>', 'testbed'),
                      setIconRef('probe-alias', 'default', { name: 'probe', collection: 'testbed' }),
                  ];
                  const icons = [['probe', 'testbed'], ['probe-alias', 'default']].map(([name, collection]) =>
                      Object.assign(document.createElement('igc-icon'), { name, collection }));
                  document.body.append(...icons);
                  await Promise.all(icons.map(icon => icon.updateComplete));
                  const rendered = icons.map(icon => icon.shadowRoot.innerHTML.includes('probe-path'));
                  return [...rendered, returned.every(value => value instanceof Promise)].join(', ');
              }",
            "/" + ApiPath);

        Assert.That(result, Is.EqualTo("true, true, true"));
    }

    // igniteui-webcomponents announces the theme on window; every bundled copy of it listens there.
    [Test]
    public async Task ConfigureTheme_ThroughApi_AnnouncesTheThemePageWide()
    {
        await OpenScriptsPageAsync();

        var result = await Page.EvaluateAsync<string>(
            @"async path => {
                  const { configureTheme } = await import(path);
                  const seen = [];
                  window.addEventListener('igc-change-theme', e => seen.push(`${e.detail.theme} ${e.detail.themeVariant}`));
                  configureTheme('material', 'dark');
                  configureTheme('fluent');
                  return seen.join(', ');
              }",
            "/" + ApiPath);

        Assert.That(result, Is.EqualTo("material dark, fluent light"));
    }

    // Opened outside the Blazor app, so nothing else loads the grid.
    [Test]
    public async Task ApiModule_ExportsOnlyItsApi_WithoutLoadingTheGrid()
    {
        await Page.GotoAsync(Host.ServerAddress + ApiPath);

        var result = await Page.EvaluateAsync<string>(
            @"async () => {
                  const api = await import('./api.js');
                  const gridLoaded = performance.getEntriesByType('resource').some(e => e.name.includes('blazor-igc-grid-lite'));
                  return `${Object.keys(api).sort().join(',')} ${gridLoaded} ${customElements.get('igc-grid-lite') !== undefined}`;
              }");

        Assert.That(result, Is.EqualTo("configureTheme,html,registerIcon,registerIconFromText,registerScript,removeScript,setIconRef false false"));
    }
}
