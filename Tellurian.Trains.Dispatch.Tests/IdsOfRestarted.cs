using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Tests;

// Reads the recorded entries with the ids the sections have in the restarted broker when it replays them.
internal sealed class IdsOfRestarted(ITrainRegisterProvider recorded, Broker before) : ITrainRegisterProvider
{
    private readonly Dictionary<int, (string, int)> _keysOfRecorded = before.TrainSections.ToDictionary(s => s.Id, Key);

    public Broker? Restarted { get; set; }
    public bool HasEntries => recorded.HasEntries;
    public Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default) => recorded.RecordAsync(entry, cancellationToken);
    public Task ClearAsync(CancellationToken cancellationToken = default) => recorded.ClearAsync(cancellationToken);

    public async Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default)
    {
        var newIds = Restarted!.TrainSections.ToDictionary(Key, s => s.Id);
        var entries = await recorded.ReadAsync(cancellationToken);
        return [.. entries.Select(entry => entry switch
        {
            TrainActionEntry done when _keysOfRecorded.TryGetValue(done.SectionId, out var key) => done with { SectionId = newIds[key] },
            TrackChangedEntry changed when _keysOfRecorded.TryGetValue(changed.SectionId, out var key) => changed with { SectionId = newIds[key] },
            _ => entry,
        })];
    }

    private static (string, int) Key(TrainSection section) => (section.Departure.Train.Identity.ToString(), section.Departure.SequenceNumber);
}
