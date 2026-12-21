using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The whole server in memory, with a folder of its own for the recorded dispatch state, so no state is left in the server
// project or shared between tests running at the same time. The folder is deleted with the server.
internal abstract class IsolatedServer : WebApplicationFactory<Program>
{
    private const int MostAttempts = 20;
    private static readonly TimeSpan BetweenAttempts = TimeSpan.FromMilliseconds(100);

    public string StateFolder { get; } = Directory.CreateTempSubdirectory("dispatch-state-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("DispatchState:Folder", StateFolder);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) DeleteStateFolder();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        DeleteStateFolder();
    }

    // Another program, such as a virus scanner, may have a file just written open for a moment after the server has closed it.
    private void DeleteStateFolder()
    {
        for (var attempt = 1; Directory.Exists(StateFolder); attempt++)
        {
            try
            {
                Directory.Delete(StateFolder, recursive: true);
            }
            catch (IOException) when (attempt < MostAttempts)
            {
                Thread.Sleep(BetweenAttempts);
            }
        }
    }
}
