using System.Text.Json;
using Bunit;
using IgniteUI.Blazor.Controls;
using IgniteUI.Blazor.Controls.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Moq;

namespace IgniteUI.Blazor.GridLite.Tests;

/// <summary>
/// Verifies that the public API of <see cref="IgbGridLite{TItem}"/> drives the
/// JS interop layer correctly: right identifiers, right grid id, and correctly
/// serialized payloads. The JS side itself is stubbed by bUnit's JSInterop, so
/// these tests validate everything up to the JS boundary.
/// </summary>
public class GridLiteJsInteropTests : GridLiteTestBase
{
    private const string Api = "blazor_igc_grid_lite";

    private static JsonElement ParseJsonArgument(object? argument)
    {
        using var doc = JsonDocument.Parse(Assert.IsType<string>(argument));
        return doc.RootElement.Clone();
    }

    [Fact]
    public void InitialRender_InvokesRenderGrid_WithFullConfig()
    {
        var cut = RenderGrid();

        var invocation = GridApi.VerifyInvoke($"{Api}.renderGrid");
        Assert.Equal(3, invocation.Arguments.Count);
        Assert.NotNull(invocation.Arguments[0]); // DotNetObjectReference for JS -> .NET callbacks

        var config = ParseJsonArgument(invocation.Arguments[2]);
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), config.GetProperty("id").GetString());
        Assert.Equal(Items.Count, config.GetProperty("data").GetArrayLength());
        Assert.False(config.GetProperty("autoGenerate").GetBoolean());
        Assert.False(config.GetProperty("adoptRootStyles").GetBoolean());
    }

    [Fact]
    public void InitialRender_SerializesInitialState_InConfig()
    {
        RenderGrid(ps => ps
            .Add(x => x.SortingOptions, new IgbGridLiteSortingOptions { Mode = GridLiteSortingMode.Single })
            .Add(x => x.SortingExpressions,
            [
                new IgbGridLiteSortingExpression { Key = "Name", Direction = GridLiteSortingDirection.Descending },
            ])
            .Add(x => x.FilterExpressions,
            [
                new IgbGridLiteFilterExpression { Key = "Name", Condition = "contains", SearchTerm = "a" },
            ]));

        var config = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[2]);

        Assert.Equal("single", config.GetProperty("sortingOptions").GetProperty("mode").GetString());

        var sort = config.GetProperty("sortingExpressions")[0];
        Assert.Equal("Name", sort.GetProperty("key").GetString());
        Assert.Equal("descending", sort.GetProperty("direction").GetString());

        var filter = config.GetProperty("filterExpressions")[0];
        Assert.Equal("contains", filter.GetProperty("condition").GetString());
        Assert.Equal("a", filter.GetProperty("searchTerm").GetString());
    }

    [Fact]
    public void InitialRender_PassesEventFlags_ForBoundCallbacks()
    {
        RenderGrid(ps => ps
            .Add(x => x.Sorting, (IgbGridLiteSortingEventArgs _) => { })
            .Add(x => x.Filtered, (IgbGridLiteFilteredEventArgs _) => { }));

        var config = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[2]);
        var flags = config.GetProperty("events");

        Assert.True(flags.GetProperty("hasSorting").GetBoolean());
        Assert.False(flags.GetProperty("hasSorted").GetBoolean());
        Assert.False(flags.GetProperty("hasFiltering").GetBoolean());
        Assert.True(flags.GetProperty("hasFiltered").GetBoolean());
    }

    [Fact]
    public void InitialRender_PassesScriptNames()
    {
        RenderGrid(ps => ps
            .Add(x => x.SortingScript, "onSorting")
            .Add(x => x.SortedScript, "onSorted")
            .Add(x => x.FilteringScript, "onFiltering")
            .Add(x => x.FilteredScript, "onFiltered"));

        var flags = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[2]).GetProperty("events");

        Assert.Equal("onSorting", flags.GetProperty("sortingScript").GetString());
        Assert.Equal("onSorted", flags.GetProperty("sortedScript").GetString());
        Assert.Equal("onFiltering", flags.GetProperty("filteringScript").GetString());
        Assert.Equal("onFiltered", flags.GetProperty("filteredScript").GetString());
        Assert.False(flags.GetProperty("hasSorting").GetBoolean());
    }

    [Fact]
    public void InitialRender_OmitsUnsetScriptNames()
    {
        RenderGrid();

        var flags = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[2]).GetProperty("events");

        foreach (var script in new[] { "sortingScript", "sortedScript", "filteringScript", "filteredScript" })
        {
            Assert.False(flags.TryGetProperty(script, out _), $"expected no '{script}'");
        }
    }

    [Fact]
    public void InitialRender_FiresRenderedCallback()
    {
        var renderedCount = 0;

        var cut = RenderGrid(ps => ps.Add(x => x.Rendered, () => renderedCount++));

        cut.WaitForAssertion(() => Assert.Equal(1, renderedCount));
    }

    // bUnit cannot hold back a call that returns an IJSObjectReference, so this swaps in a runtime whose import waits.
    private sealed class HeldScriptLoad
    {
        private readonly TaskCompletionSource<IJSObjectReference> import = new();

        public HeldScriptLoad(BunitServiceProvider services)
        {
            var runtime = new Mock<IJSRuntime>();
            runtime.Setup(r => r.InvokeAsync<IJSObjectReference>("import", It.IsAny<object?[]?>()))
                .Returns(new ValueTask<IJSObjectReference>(import.Task));
            services.AddSingleton(runtime.Object);
        }

        public Mock<IJSObjectReference> GridApi { get; } = new();

        public IEnumerable<object?> GridApiCalls => GridApi.Invocations.Select(i => i.Arguments.FirstOrDefault() ?? i.Method.Name);

        public void Complete() => import.SetResult(GridApi.Object);

        public void Fail(Exception exception) => import.SetException(exception);
    }

    // Without the wait, a call made while the grid's script loads is dropped.
    [Fact]
    public async Task SortAsync_BeforeClientRender_RunsAfterIt()
    {
        var load = new HeldScriptLoad(Services);
        var cut = Render<IgbGridLite<TestItem>>(ps => ps.Add(x => x.Data, Items));

        var sort = cut.InvokeAsync(() => cut.Instance.SortAsync(new IgbGridLiteSortingExpression { Key = "Name" }));
        await cut.InvokeAsync(load.Complete);
        await sort;

        Assert.Equal([$"{Api}.renderGrid", $"{Api}.sort"], load.GridApiCalls);
    }

    // Without it, a call made before a failed first render never returns.
    [Fact]
    public async Task SortAsync_BeforeFailedClientRender_Returns()
    {
        var load = new HeldScriptLoad(Services);
        var cut = Render<IgbGridLite<TestItem>>(ps => ps.Add(x => x.Data, Items));

        var sort = cut.InvokeAsync(() => cut.Instance.SortAsync(new IgbGridLiteSortingExpression { Key = "Name" }));
        await cut.InvokeAsync(() => load.Fail(new JSException("module failed to load")));

        await sort.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(load.GridApiCalls);
    }

    // Without the check, the grid renders on the client after disposal and its .NET reference is never released.
    [Fact]
    public async Task DisposingWhileScriptLoads_DoesNotRenderAfterwards()
    {
        var load = new HeldScriptLoad(Services);
        var cut = Render<IgbGridLite<TestItem>>(ps => ps.Add(x => x.Data, Items));

        await DisposeComponentsAsync();
        await cut.InvokeAsync(load.Complete);

        cut.WaitForAssertion(() => load.GridApi.Verify(x => x.DisposeAsync(), Times.Once));
        Assert.Equal([$"{Api}.destroyGrid", nameof(IJSObjectReference.DisposeAsync)], load.GridApiCalls);
    }

    // Without the check, a render that resumes after disposal registers the grid on the client again
    // after destroyGrid removed it.
    [Fact]
    public async Task DisposingWhileRenderYields_DoesNotRenderAfterwards()
    {
        var load = new HeldScriptLoad(Services);
        var cut = Render<IgbGridLite<TestItem>>(ps => ps.Add(x => x.Data, Items));

        // Completing the load runs the first render inline up to its yield, so the disposal lands in that yield.
        await cut.InvokeAsync(async () =>
        {
            load.Complete();
            await DisposeComponentsAsync();
        });

        cut.WaitForAssertion(() => load.GridApi.Verify(x => x.DisposeAsync(), Times.Once));
        Assert.Equal([$"{Api}.destroyGrid", nameof(IJSObjectReference.DisposeAsync)], load.GridApiCalls);
    }

    // Without it, a failed destroyGrid leaves the .NET reference registered with the client, which keeps the grid alive.
    [Fact]
    public async Task FailedDestroyGrid_StillReleasesDotNetReference()
    {
        var cut = RenderGrid();
        var reference = Assert.IsType<DotNetObjectReference<JSHandler<TestItem>>>(
            GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[0]);
        GridApi.SetupVoid($"{Api}.destroyGrid", _ => true).SetException(new JSException("destroyGrid failed"));

        await DisposeComponentsAsync();

        GridApi.VerifyInvoke($"{Api}.destroyGrid");
        Assert.Throws<ObjectDisposedException>(() => reference.Value);
    }

    // Without it, a callback bound after the first render has no listener on the client and never fires.
    [Fact]
    public void BindingCallbackAfterRender_InvokesUpdateGrid_WithEventFlags()
    {
        var cut = RenderGrid();

        cut.Render(ps => ps.Add(x => x.Sorted, (IgbGridLiteSortedEventArgs _) => { }));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.True(update.GetProperty("events").GetProperty("hasSorted").GetBoolean());
            Assert.False(update.GetProperty("events").GetProperty("hasSorting").GetBoolean());
        });
    }

    // Without it, a script set or changed after the first render never reaches the client's listeners.
    [Fact]
    public void ChangingScript_InvokesUpdateGrid_WithEventFlags()
    {
        var cut = RenderGrid();

        cut.Render(ps => ps.Add(x => x.SortingScript, "onSorting"));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.Equal("onSorting", update.GetProperty("events").GetProperty("sortingScript").GetString());
        });
    }

    [Fact]
    public void ClearingScript_InvokesUpdateGrid_WithoutIt()
    {
        var cut = RenderGrid(ps => ps.Add(x => x.FilteringScript, "onFiltering"));

        cut.Render(ps => ps.Add(x => x.FilteringScript, null));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.False(update.GetProperty("events").TryGetProperty("filteringScript", out _));
        });
    }

    [Fact]
    public void UnchangedScript_DoesNotInvokeUpdateGrid()
    {
        var cut = RenderGrid(ps => ps.Add(x => x.SortingScript, "onSorting"));

        cut.Render(ps => ps.Add(x => x.SortingScript, "onSorting"));

        GridApi.VerifyNotInvoke($"{Api}.updateGrid");
    }

    // Without it, an exception from the app's handler is swallowed and never reaches the browser console.
    [Fact]
    public async Task EventHandlerException_PropagatesToTheJsCaller()
    {
        var cut = RenderGrid(ps => ps
            .Add(x => x.Sorted, (IgbGridLiteSortedEventArgs _) => throw new InvalidOperationException("sorted"))
            .Add(x => x.Filtered, (IgbGridLiteFilteredEventArgs _) => throw new InvalidOperationException("filtered")));
        var handler = Assert.IsType<DotNetObjectReference<JSHandler<TestItem>>>(
            GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[0]).Value;

        var sorted = JsonSerializer.SerializeToElement(new { key = "Name", direction = "ascending" });
        var filtered = JsonSerializer.SerializeToElement(new { key = "Name", state = Array.Empty<object>() });

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => handler.JSSorted(sorted)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => handler.JSFiltered(filtered)));
    }

    [Fact]
    public async Task SortAsync_SingleExpression_InvokesSort_WithCamelCasePayload()
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.SortAsync(new IgbGridLiteSortingExpression
        {
            Key = "Name",
            Direction = GridLiteSortingDirection.Descending,
        }));

        var invocation = GridApi.VerifyInvoke($"{Api}.sort");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        var expression = ParseJsonArgument(invocation.Arguments[1]);
        Assert.Equal("Name", expression.GetProperty("key").GetString());
        Assert.Equal("descending", expression.GetProperty("direction").GetString());
    }

    [Fact]
    public async Task SortAsync_ExpressionList_InvokesSort_WithArrayPayload()
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.SortAsync(
        [
            new IgbGridLiteSortingExpression { Key = "Name", Direction = GridLiteSortingDirection.Ascending },
            new IgbGridLiteSortingExpression { Key = "Price", Direction = GridLiteSortingDirection.Descending },
        ]));

        var expressions = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.sort").Arguments[1]);
        Assert.Equal(2, expressions.GetArrayLength());
        Assert.Equal("ascending", expressions[0].GetProperty("direction").GetString());
        Assert.Equal("Price", expressions[1].GetProperty("key").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Name")]
    public async Task ClearSortAsync_InvokesClearSort_WithOptionalKey(string? key)
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.ClearSortAsync(key));

        var invocation = GridApi.VerifyInvoke($"{Api}.clearSort");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        Assert.Equal(key, invocation.Arguments[1]);
    }

    [Fact]
    public async Task FilterAsync_SingleExpression_InvokesFilter_WithCamelCasePayload()
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.FilterAsync(new IgbGridLiteFilterExpression
        {
            Key = "Name",
            Condition = "contains",
            SearchTerm = "Cha",
        }));

        var invocation = GridApi.VerifyInvoke($"{Api}.filter");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        var expression = ParseJsonArgument(invocation.Arguments[1]);
        Assert.Equal("Name", expression.GetProperty("key").GetString());
        Assert.Equal("contains", expression.GetProperty("condition").GetString());
        Assert.Equal("Cha", expression.GetProperty("searchTerm").GetString());
    }

    public static TheoryData<object, string> SearchTerms => new()
    {
        { 5, "5" },
        { 5u, "5" },
        { true, "true" },
        { new DateTime(2026, 9, 25, 0, 0, 0, DateTimeKind.Utc), "\"2026-09-25T00:00:00Z\"" },
        { DayOfWeek.Friday, "5" },
    };

    // Search terms are compared against the data, so any type the data can hold must serialize, and the same way.
    [Theory]
    [MemberData(nameof(SearchTerms))]
    public async Task FilterAsync_WritesSearchTerm_ByItsRuntimeType(object searchTerm, string expectedJson)
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.FilterAsync(new IgbGridLiteFilterExpression
        {
            Key = "Price",
            Condition = "equals",
            SearchTerm = searchTerm,
        }));

        var expression = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.filter").Arguments[1]);
        Assert.Equal(expectedJson, expression.GetProperty("searchTerm").GetRawText());
    }

    [Fact]
    public async Task FilterAsync_ExpressionList_InvokesFilter_WithArrayPayload()
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.FilterAsync(
        [
            new IgbGridLiteFilterExpression { Key = "Name", Condition = "contains", SearchTerm = "a" },
            new IgbGridLiteFilterExpression { Key = "Name", Condition = "contains", SearchTerm = "b", Criteria = GridLiteFilterCriteria.Or },
        ]));

        var expressions = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.filter").Arguments[1]);
        Assert.Equal(2, expressions.GetArrayLength());
        Assert.Equal("or", expressions[1].GetProperty("criteria").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Name")]
    public async Task ClearFilterAsync_InvokesClearFilter_WithOptionalKey(string? key)
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.ClearFilterAsync(key));

        var invocation = GridApi.VerifyInvoke($"{Api}.clearFilter");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        Assert.Equal(key, invocation.Arguments[1]);
    }

    [Fact]
    public async Task NavigateToAsync_InvokesNavigateTo_WithAllArguments()
    {
        var cut = RenderGrid();

        await cut.InvokeAsync(() => cut.Instance.NavigateToAsync(5, "Price", activate: true));

        var invocation = GridApi.VerifyInvoke($"{Api}.navigateTo");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        Assert.Equal(5, invocation.Arguments[1]);
        Assert.Equal("Price", invocation.Arguments[2]);
        Assert.True(Assert.IsType<bool>(invocation.Arguments[3]));
    }

    [Fact]
    public async Task PublicMethods_RejectNullArguments_WithoutCallingJs()
    {
        var cut = RenderGrid();

        // Deliberate nulls: the guards exist for callers with nullable analysis off.
        await Assert.ThrowsAsync<ArgumentNullException>(() => cut.InvokeAsync(() => cut.Instance.SortAsync((IgbGridLiteSortingExpression)null!)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => cut.InvokeAsync(() => cut.Instance.SortAsync((IEnumerable<IgbGridLiteSortingExpression>)null!)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => cut.InvokeAsync(() => cut.Instance.FilterAsync((IgbGridLiteFilterExpression)null!)));
        await Assert.ThrowsAsync<ArgumentNullException>(() => cut.InvokeAsync(() => cut.Instance.FilterAsync((IEnumerable<IgbGridLiteFilterExpression>)null!)));

        GridApi.VerifyNotInvoke($"{Api}.sort");
        GridApi.VerifyNotInvoke($"{Api}.filter");
    }

    // Apps test their own components with bUnit's loose JSInterop too, where an unconfigured call yields default.
    [Fact]
    public async Task GetColumnsAsync_ReturnsEmpty_WhenJsReturnsNothing()
    {
        var cut = RenderGrid();

        var columns = await cut.InvokeAsync(() => cut.Instance.GetColumnsAsync());

        Assert.Empty(columns);
    }

    [Fact]
    public async Task GetColumnsAsync_ReturnsColumns_FromJsResult()
    {
        var cut = RenderGrid();
        var expected = new[]
        {
            new IgbGridLiteColumnConfiguration { Field = "Name", Sortable = true },
            new IgbGridLiteColumnConfiguration { Field = "Price", DataType = GridLiteColumnDataType.Number },
        };
        GridApi.Setup<JsonElement>($"{Api}.getColumns", _ => true).SetResult(JsonSerializer.SerializeToElement(expected));

        var columns = await cut.InvokeAsync(() => cut.Instance.GetColumnsAsync());

        var invocation = GridApi.VerifyInvoke($"{Api}.getColumns");
        Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
        Assert.Equal(2, columns.Length);
        Assert.Equal("Name", columns[0].Field);
        Assert.True(columns[0].Sortable);
        Assert.Equal("Price", columns[1].Field);
        Assert.Equal(GridLiteColumnDataType.Number, columns[1].DataType);
    }

    [Fact]
    public void ChangingData_InvokesUpdateGrid_WithOnlyChangedKeys()
    {
        var cut = RenderGrid();
        var newData = new List<TestItem> { new() { Id = 9, Name = "Tofu", Price = 23.25 } };

        cut.Render(ps => ps.Add(x => x.Data, newData));

        cut.WaitForAssertion(() =>
        {
            var invocation = GridApi.VerifyInvoke($"{Api}.updateGrid");
            Assert.Equal(cut.Find("igc-grid-lite").GetAttribute("id"), invocation.Arguments[0]);
            var update = ParseJsonArgument(invocation.Arguments[1]);
            Assert.Single(update.EnumerateObject());
            Assert.Equal(1, update.GetProperty("data").GetArrayLength());
        });
    }

    [Fact]
    public void InitialRender_WithoutData_SendsEmptyArray()
    {
        var cut = Render<IgbGridLite<TestItem>>();

        cut.WaitForAssertion(() =>
        {
            var config = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.renderGrid").Arguments[2]);
            Assert.Equal(JsonValueKind.Array, config.GetProperty("data").ValueKind);
            Assert.Equal(0, config.GetProperty("data").GetArrayLength());
        });
    }

    [Fact]
    public void ResettingDataToNull_InvokesUpdateGrid_WithEmptyArray()
    {
        var cut = RenderGrid();

        cut.Render(ps => ps.Add(x => x.Data, (IEnumerable<TestItem>?)null));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.Equal(0, update.GetProperty("data").GetArrayLength());
        });
    }

    // The web component throws on null for these, so a reset has to arrive as the component's default.
    [Fact]
    public void ResettingToNull_InvokesUpdateGrid_WithComponentDefaults()
    {
        var cut = RenderGrid(ps => ps
            .Add(x => x.SortingOptions, new IgbGridLiteSortingOptions { Mode = GridLiteSortingMode.Single })
            .Add(x => x.SortingExpressions, [new IgbGridLiteSortingExpression { Key = "Name", Direction = GridLiteSortingDirection.Ascending }])
            .Add(x => x.FilterExpressions, [new IgbGridLiteFilterExpression { Key = "Name", Condition = "contains", SearchTerm = "a" }]));

        cut.Render(ps => ps
            .Add(x => x.SortingOptions, null)
            .Add(x => x.SortingExpressions, null)
            .Add(x => x.FilterExpressions, null));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.Equal("multiple", update.GetProperty("sortingOptions").GetProperty("mode").GetString());
            Assert.Equal(0, update.GetProperty("sortingExpressions").GetArrayLength());
            Assert.Equal(0, update.GetProperty("filterExpressions").GetArrayLength());
        });
    }

    [Fact]
    public void ChangingMultipleParameters_InvokesUpdateGrid_WithAllChangedKeys()
    {
        var cut = RenderGrid();

        cut.Render(ps => ps
            .Add(x => x.AutoGenerate, true)
            .Add(x => x.SortingOptions, new IgbGridLiteSortingOptions { Mode = GridLiteSortingMode.Single }));

        cut.WaitForAssertion(() =>
        {
            var update = ParseJsonArgument(GridApi.VerifyInvoke($"{Api}.updateGrid").Arguments[1]);
            Assert.True(update.GetProperty("autoGenerate").GetBoolean());
            Assert.Equal("single", update.GetProperty("sortingOptions").GetProperty("mode").GetString());
            Assert.False(update.TryGetProperty("data", out _)); // unchanged parameter not resent
        });
    }

    [Fact]
    public void UnchangedParameters_DoNotInvokeUpdateGrid()
    {
        var cut = RenderGrid();

        cut.Render(ps => ps.Add(x => x.Data, Items)); // same reference

        GridApi.VerifyNotInvoke($"{Api}.updateGrid");
        GridApi.VerifyInvoke($"{Api}.renderGrid", calledTimes: 1); // no re-render either
    }

    [Fact]
    public async Task Dispose_InvokesDestroyGrid()
    {
        var cut = RenderGrid();
        var gridId = cut.Find("igc-grid-lite").GetAttribute("id");

        await DisposeComponentsAsync();

        cut.WaitForAssertion(() =>
        {
            var invocation = GridApi.VerifyInvoke($"{Api}.destroyGrid");
            Assert.Equal(gridId, invocation.Arguments[0]);
        });
    }
}
