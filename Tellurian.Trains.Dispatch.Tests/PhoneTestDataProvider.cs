using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

/// <summary>
/// Test data for stations dispatched by phone: stations A, B, C and D in a row on a single track, each with a
/// dispatcher; which of them work by phone is set by the tests.
/// </summary>
/// <remarks>
/// Trains:
/// - TR 101: A 10:00 → B 10:05/10:06 → C 10:11/10:12 → D 10:17
/// - TR 103: A 10:20 → B 10:25, following 101
/// - TR 202: B 10:30 → A 10:35, starting at B
/// </remarks>
internal sealed class PhoneTestDataProvider : IBrokerDataProvider
{
    private readonly Station _a = NewStation("Station A", "A");
    private readonly Station _b = NewStation("Station B", "B");
    private readonly Station _c = NewStation("Station C", "C");
    private readonly Station _d = NewStation("Station D", "D");
    private readonly TrackStretch _ab;
    private readonly TrackStretch _bc;
    private readonly TrackStretch _cd;
    private readonly Company _company = new("Test Railway", "TR");
    private List<Train> _trains = [];

    public PhoneTestDataProvider()
    {
        _ab = new TrackStretch(_a, _b) { Id = 0 };
        _bc = new TrackStretch(_b, _c) { Id = 0 };
        _cd = new TrackStretch(_c, _d) { Id = 0 };
    }

    private static Station NewStation(string name, string signature) =>
        new(name, signature) { Id = 0, Tracks = [new StationTrack("1"), new StationTrack("2")] };

    public Task<IEnumerable<OperationPlace>> GetOperationPlacesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<OperationPlace>>([_a, _b, _c, _d]);

    public Task<IEnumerable<TrackStretch>> GetTrackStretchesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<TrackStretch>>([_ab, _bc, _cd]);

    public Task<IEnumerable<DispatchStretch>> GetDispatchStretchesAsync(CancellationToken cancellationToken = default)
    {
        List<TrackStretch> all = [_ab, _bc, _cd];
        return Task.FromResult<IEnumerable<DispatchStretch>>(
        [
            new DispatchStretch(_a, _b, all) { Id = 0 },
            new DispatchStretch(_b, _c, all) { Id = 0 },
            new DispatchStretch(_c, _d, all) { Id = 0 },
        ]);
    }

    public Task<IEnumerable<Train>> GetTrainsAsync(CancellationToken cancellationToken = default)
    {
        _trains =
        [
            new Train(_company, new Identity("TR", 101)) { Id = 0 },
            new Train(_company, new Identity("TR", 103)) { Id = 0 },
            new Train(_company, new Identity("TR", 202)) { Id = 0 },
        ];
        return Task.FromResult<IEnumerable<Train>>(_trains);
    }

    public Task<IEnumerable<TrainStationCall>> GetTrainStationCallsAsync(CancellationToken cancellationToken = default)
    {
        IEnumerable<TrainStationCall> calls =
        [
            .. Calls(_trains[0], (_a, 0, 0), (_b, 5, 6), (_c, 11, 12), (_d, 17, 17)),
            .. Calls(_trains[1], (_a, 20, 20), (_b, 25, 25)),
            .. Calls(_trains[2], (_b, 30, 30), (_a, 35, 35)),
        ];
        return Task.FromResult(calls);
    }

    private static IEnumerable<TrainStationCall> Calls(Train train, params (Station Station, int Arrival, int Departure)[] stops) =>
        stops.Select((stop, index) => new TrainStationCall(train, stop.Station, new CallTime
        {
            ArrivalTime = TimeSpan.FromHours(10) + TimeSpan.FromMinutes(stop.Arrival),
            DepartureTime = TimeSpan.FromHours(10) + TimeSpan.FromMinutes(stop.Departure),
        })
        {
            Id = 0,
            PlannedTrack = stop.Station.Tracks[0],
            IsArrival = index > 0,
            IsDeparture = index < stops.Length - 1,
            SequenceNumber = index + 1,
        });
}
