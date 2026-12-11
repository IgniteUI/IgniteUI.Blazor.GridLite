using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.JSInterop;

namespace IgniteUI.Blazor.Controls.Internal;

/// <summary>
/// The synchronous [JSImport] call that hands a <see cref="ColumnarBatch"/> to the grid's script. WebAssembly only;
/// other hosts send <c>Data</c> as JSON.
/// </summary>
[SupportedOSPlatform("browser")]
internal static partial class ColumnarInterop
{
    private const string ModuleName = "IgniteUI.Blazor.GridLite";

    private static Task<bool>? load;

    /// <summary>
    /// Imports the grid's script for [JSImport], once per app, from the URL the <see cref="JSLoader"/> module reports,
    /// so both share one module instance under any import map or fingerprinting. False on failure: grids stay on JSON.
    /// </summary>
    public static Task<bool> EnsureLoadedAsync(IJSObjectReference module) => load ??= LoadAsync(module);

    private static async Task<bool> LoadAsync(IJSObjectReference module)
    {
        try
        {
            var url = await module.InvokeAsync<string>("blazor_igc_grid_lite.moduleUrl");
            await JSHost.ImportAsync(ModuleName, url);
            return true;
        }
        catch
        {
            // Cached for the app: a faulted task would fail every grid's first render.
            return false;
        }
    }

    /// <summary>
    /// Sends the rows for <paramref name="gridId"/>. With <paramref name="render"/> they wait for <c>renderGrid</c>;
    /// otherwise they replace the grid's data, or are dropped if the grid is gone.
    /// </summary>
    public static void Send(string gridId, bool render, ColumnarBatch batch)
        => SetColumnarData(gridId, render, batch.Count, batch.Names, batch.Kinds, batch.Parents, batch.Sizes, batch.Numbers,
            batch.CharBytes, batch.Lengths);

    [JSImport("setColumnarData", ModuleName)]
    private static partial void SetColumnarData(
        string gridId,
        bool render,
        int count,
        [JSMarshalAs<JSType.Array<JSType.String>>] string[] names,
        [JSMarshalAs<JSType.MemoryView>] Span<int> kinds,
        [JSMarshalAs<JSType.MemoryView>] Span<int> parents,
        [JSMarshalAs<JSType.MemoryView>] Span<int> sizes,
        [JSMarshalAs<JSType.MemoryView>] Span<double> numbers,
        [JSMarshalAs<JSType.MemoryView>] Span<byte> chars,
        [JSMarshalAs<JSType.MemoryView>] Span<int> lengths);
}
