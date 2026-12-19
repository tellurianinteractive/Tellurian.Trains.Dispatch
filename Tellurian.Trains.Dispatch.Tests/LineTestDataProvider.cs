using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Tests;

/// <summary>
/// Test data for who has the line: stations A and B with a place S between them, where A controls a signal or which no one
/// marks. The trains 101 and 103 run from A to B, and 202 from B to A.
/// </summary>
internal sealed class LineTestDataProvider : IBrokerDataProvider
{
    private static readonly int[] Numbers = [101, 103, 202];

    private readonly Station _a = NewStation("A");
    private readonly Station _b = NewStation("B");
    private readonly OperationPlace _s;
    private readonly TrackStretch _as;
    private readonly TrackStretch _sb;
    private readonly Company _company = new("Test Railway", "TR");
    private List<Train> _trains = [];

    public LineTestDataProvider(int tracks, bool hasSignal = false, bool isLeftHand = false)
    {
        _s = hasSignal ? new SignalControlledPlace("Place S", "S", _a.Id) { Id = 0 } : new OtherPlace("Place S", "S") { Id = 0 };
        _as = new TrackStretch(_a, _s, NewTracks(tracks)) { Id = 0, IsLeftHandTraffic = isLeftHand };
        _sb = new TrackStretch(_s, _b, NewTracks(tracks)) { Id = 0, IsLeftHandTraffic = isLeftHand };
    }

    private static Station NewStation(string signature) =>
        new($"Station {signature}", signature) { Id = 0, Tracks = [new StationTrack("1"), new StationTrack("2")] };

    private static List<Track> NewTracks(int count) =>
        [.. Enumerable.Range(1, count).Select(number => new Track($"{number}", TrackOperationDirection.DoubleDirected))];

    public Task<IEnumerable<OperationPlace>> GetOperationPlacesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<OperationPlace>>([_a, _s, _b]);

    public Task<IEnumerable<TrackStretch>> GetTrackStretchesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<TrackStretch>>([_as, _sb]);

    public Task<IEnumerable<DispatchStretch>> GetDispatchStretchesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<DispatchStretch>>([new DispatchStretch(_a, _b, [_as, _sb]) { Id = 0 }]);

    public Task<IEnumerable<Train>> GetTrainsAsync(CancellationToken cancellationToken = default)
    {
        _trains = [.. Numbers.Select(number => new Train(_company, new Identity("TR", number)) { Id = 0 })];
        return Task.FromResult<IEnumerable<Train>>(_trains);
    }

    public Task<IEnumerable<TrainStationCall>> GetTrainStationCallsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IEnumerable<TrainStationCall>>([.. Calls(_trains[0], _a, _b, 0), .. Calls(_trains[1], _a, _b, 5), .. Calls(_trains[2], _b, _a, 5)]);

    private static IEnumerable<TrainStationCall> Calls(Train train, Station from, Station to, int minute) =>
    [
        new TrainStationCall(train, from, At(minute)) { Id = 0, PlannedTrack = from.Tracks[0], IsArrival = false, SequenceNumber = 1 },
        new TrainStationCall(train, to, At(minute + 10)) { Id = 0, PlannedTrack = to.Tracks[0], IsDeparture = false, SequenceNumber = 2 },
    ];

    private static CallTime At(int minute) =>
        new() { ArrivalTime = new TimeSpan(10, minute, 0), DepartureTime = new TimeSpan(10, minute, 0) };
}
