using Microsoft.JSInterop;

namespace IgniteUI.Blazor.Controls.Internal;

internal static class JSLoader
{
    private const string ModulePath = "./_content/IgniteUI.Blazor.GridLite/js/blazor-igc-grid-lite.js";

    public static async Task<IJSObjectReference?> LoadAsync(IJSRuntime jsRuntime)
    {
        try
        {
            return await jsRuntime.InvokeAsync<IJSObjectReference>(
                "import", ModulePath);
        }
        catch (JSDisconnectedException)
        {
            // The guard is required by the BL0016 analyzer (.NET 11 SDK). Null means only "the circuit is gone";
            // keep the catch narrow so any other load failure still surfaces.
            return null;
        }
    }
}
