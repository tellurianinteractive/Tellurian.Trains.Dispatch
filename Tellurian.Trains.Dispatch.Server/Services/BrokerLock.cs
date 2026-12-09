namespace Tellurian.Trains.Dispatch.Server.Services;

// The broker is one object shared by every request, and its trains and sections are not thread-safe. Everything that
// changes them (actions, stations by phone, loading a plan) and everything that reads them for a station's page holds
// this lock, so dispatchers acting at the same moment are handled one at a time and no page shows a half-made change.
public sealed class BrokerLock : IDisposable
{
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            return await work();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task RunAsync(Func<Task> work, CancellationToken cancellationToken = default) =>
        await RunAsync(async () => { await work(); return true; }, cancellationToken);

    // For work that only reads, and does it synchronously.
    public Task<T> ReadAsync<T>(Func<T> read, CancellationToken cancellationToken = default) =>
        RunAsync(() => Task.FromResult(read()), cancellationToken);

    public void Dispose() => _semaphore.Dispose();
}
