using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Data;

/// <summary>
/// Keeps the train register in memory, for testing: a new broker given the same provider replays it, as on a restart.
/// </summary>
public sealed class InMemoryTrainRegisterProvider : ITrainRegisterProvider
{
    private readonly List<TrainRegisterEntry> _entries = [];
    private readonly Lock _lock = new();

    /// <inheritdoc />
    public bool HasEntries
    {
        get
        {
            lock (_lock) return _entries.Count > 0;
        }
    }

    /// <summary>The recorded entries, in the order they were recorded.</summary>
    public IReadOnlyList<TrainRegisterEntry> Entries
    {
        get
        {
            lock (_lock) return [.. _entries];
        }
    }

    /// <inheritdoc />
    public Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default)
    {
        lock (_lock) _entries.Add(entry);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Entries);

    /// <inheritdoc />
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock) _entries.Clear();
        return Task.CompletedTask;
    }
}
