using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Brokers;

/// <summary>
/// Keeps the train register, the record of every action done, so that it can be replayed on a restart.
/// </summary>
/// <remarks>
/// An entry is recorded before the broker acts on it, and must be kept once <see cref="RecordAsync"/> returns, also if
/// the process stops at once after: what is shown to dispatchers is never more than what can be replayed. The entries
/// refer to sections, dispatchers and places by the ids they get when the timetable is loaded.
/// </remarks>
public interface ITrainRegisterProvider
{
    /// <summary>True when there are recorded entries.</summary>
    bool HasEntries { get; }

    /// <summary>
    /// Records an entry, kept when the call returns.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the recorded entries, in the order they were recorded.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the register, as when another timetable is loaded.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task ClearAsync(CancellationToken cancellationToken = default);
}
