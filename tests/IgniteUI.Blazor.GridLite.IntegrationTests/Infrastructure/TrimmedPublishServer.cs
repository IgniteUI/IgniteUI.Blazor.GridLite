using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace IgniteUI.Blazor.GridLite.IntegrationTests.Infrastructure;

/// <summary>
/// Serves the PublishSmoke app's trimmed publish output as static files on a dynamic port
/// for the TrimmedPublish browser checks. The output must already exist: CI publishes it ahead of the
/// test run, and the PublishSmoke README gives the commands for a local run.
/// </summary>
internal sealed class TrimmedPublishServer : IAsyncDisposable
{
    private readonly WebApplication app;

    public string BaseUrl { get; }

    private TrimmedPublishServer(WebApplication app, string baseUrl)
    {
        this.app = app;
        BaseUrl = baseUrl;
    }

    public static async Task<TrimmedPublishServer> StartAsync(string tfm)
    {
        var files = new PhysicalFileProvider(FindPublishOutput(tfm));

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = files,
            // Blazor publish output contains fingerprinted asset names with no mapped extension.
            ServeUnknownFileTypes = true,
        });

        await app.StartAsync().ConfigureAwait(false);
        return new TrimmedPublishServer(app, app.Urls.First());
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync().ConfigureAwait(false);
        await app.DisposeAsync().ConfigureAwait(false);
    }

    private static string FindPublishOutput(string tfm)
    {
        var wwwroot = Path.Combine(FindRepoRoot(), "tests", "IgniteUI.Blazor.GridLite.PublishSmoke",
            "bin", "Release", tfm, "publish", "wwwroot");
        if (!File.Exists(Path.Combine(wwwroot, "index.html")))
        {
            throw new InvalidOperationException(
                $"No {tfm} publish output at {wwwroot}. Publish it first: " +
                $"dotnet publish tests/IgniteUI.Blazor.GridLite.PublishSmoke -c Release -f {tfm}");
        }

        return wwwroot;
    }

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            if (dir.EnumerateFiles("*.slnx").Any())
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate the repository root (no .slnx found above " + AppContext.BaseDirectory + ").");
    }
}
