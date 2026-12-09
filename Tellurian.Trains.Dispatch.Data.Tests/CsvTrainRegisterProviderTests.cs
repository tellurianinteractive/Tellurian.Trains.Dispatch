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
