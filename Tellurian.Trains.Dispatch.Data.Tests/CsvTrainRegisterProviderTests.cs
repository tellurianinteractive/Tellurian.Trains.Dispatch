using Tellurian.Trains.Dispatch.Data.Csv;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Data.Tests;

// The train register in its CSV file: written as the entries come, and read back as they were, for a restart.
[TestClass]
public sealed class CsvTrainRegisterProviderTests
{
    private static readonly DateTimeOffset Recorded = new(2026, 12, 9, 10, 15, 30, TimeSpan.Zero);

    private string _directory = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestInitialize]
    public void Setup() => _directory = Directory.CreateTempSubdirectory("train-register-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task Entries_AreReadBackAsTheyWereRecorded_ByANewProvider()
    {
        TrainRegisterEntry[] entries =
        [
            new TrainActionEntry { Sequence = 1, RecordedAt = Recorded, At = new OperatingTime(2, new TimeSpan(5, 20, 0)), SectionId = 17, Action = DispatchAction.Depart, DispatcherId = 3 },
            new TrainActionEntry { Sequence = 2, RecordedAt = Recorded.AddSeconds(5), At = new OperatingTime(2, new TimeSpan(5, 22, 0)), SectionId = 17, Action = DispatchAction.Pass, DispatcherId = 4, PassedPlaceId = 9 },
            new DispatchedByPhoneEntry { Sequence = 3, RecordedAt = Recorded.AddSeconds(9), StationId = 5, IsDispatchedByPhone = true },
            new TrackChangedEntry { Sequence = 4, RecordedAt = Recorded.AddSeconds(12), SectionId = 18, IsAtDeparture = false, Track = "4b", DispatcherId = 3 },
            new LineAgreementEntry { Sequence = 5, RecordedAt = Recorded.AddSeconds(20), DispatcherId = 3, NeighbourId = 4, Action = LineAgreementAction.Propose },
            new LineAgreementEntry { Sequence = 6, RecordedAt = Recorded.AddSeconds(21), DispatcherId = 4, NeighbourId = 3, Action = LineAgreementAction.Reject },
            new LineAgreementEntry { Sequence = 7, RecordedAt = Recorded.AddSeconds(22), DispatcherId = 4, NeighbourId = 3, Action = LineAgreementAction.Accept },
            new LineAgreementEntry { Sequence = 8, RecordedAt = Recorded.AddSeconds(23), DispatcherId = 3, NeighbourId = 4, Action = LineAgreementAction.Revoke },
        ];
        using (var writer = new CsvTrainRegisterProvider(_directory))
        {
            foreach (var entry in entries) await writer.RecordAsync(entry, Cancellation);
        }

        using var reader = new CsvTrainRegisterProvider(_directory);
        var read = await reader.ReadAsync(Cancellation);

        Assert.IsTrue(reader.HasEntries);
        Assert.AreSequenceEqual(entries, read, "Without the clock's time, At is read back as null.");
    }

    [TestMethod]
    public async Task AnEntry_IsOnDiskWhenRecorded_BeforeTheProviderIsClosed()
    {
        using var writer = new CsvTrainRegisterProvider(_directory);
        var entry = new TrainActionEntry { Sequence = 1, RecordedAt = Recorded, SectionId = 2, Action = DispatchAction.Request, DispatcherId = 1 };

        await writer.RecordAsync(entry, Cancellation);

        var read = await new CsvTrainRegisterProvider(_directory).ReadAsync(Cancellation);
        Assert.AreEqual(entry, read.Single());
    }

    [TestMethod]
    public async Task ARegisterFromBeforeTracksCouldBeChanged_IsReadAndContinued()
    {
        await File.WriteAllTextAsync(Path.Combine(_directory, "train-register.csv"),
            "Sequence,RecordedAt,OperatingDay,TimeOfDay,Kind,SectionId,Action,DispatcherId,PassedPlaceId,StationId,IsDispatchedByPhone\r\n1,2026-12-19T03:10:50.0000000+00:00,1,05:01:00,Action,7556,AssignDriver,8,,,\r\n", Cancellation);

        var changed = new TrackChangedEntry { Sequence = 2, RecordedAt = Recorded, SectionId = 7556, IsAtDeparture = true, Track = "2", DispatcherId = 8 };
        using (var writer = new CsvTrainRegisterProvider(_directory)) await writer.RecordAsync(changed, Cancellation);

        var read = await new CsvTrainRegisterProvider(_directory).ReadAsync(Cancellation);

        Assert.HasCount(2, read);
        Assert.AreEqual((7556, DispatchAction.AssignDriver), (((TrainActionEntry)read[0]).SectionId, ((TrainActionEntry)read[0]).Action));
        Assert.AreEqual(changed, read[1]);
    }

    [TestMethod]
    public async Task Clear_RemovesTheEntries_AndRecordingStartsAFreshFile()
    {
        using var provider = new CsvTrainRegisterProvider(_directory);
        await provider.RecordAsync(new DispatchedByPhoneEntry { Sequence = 1, RecordedAt = Recorded, StationId = 5, IsDispatchedByPhone = true }, Cancellation);

        await provider.ClearAsync(Cancellation);
        Assert.IsFalse(provider.HasEntries);
        var next = new DispatchedByPhoneEntry { Sequence = 1, RecordedAt = Recorded, StationId = 6, IsDispatchedByPhone = false };
        await provider.RecordAsync(next, Cancellation);

        Assert.AreEqual(next, (await provider.ReadAsync(Cancellation)).Single());
    }
}
