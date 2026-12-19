using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Trains;

public record TrainStationCall(Train Train, OperationPlace At, CallTime Scheduled)
{
    public int Id { get; set { field = value.OrNextId; } }
    /// <summary>The track the train arrives at: the planned one, or the one it was changed to.</summary>
    public StationTrack Track => NewTrack is not null ? NewTrack : PlannedTrack;

    /// <summary>
    /// The track the train departs from: the one it arrives at, unless the departure was changed on its own, as after shunting.
    /// </summary>
    public StationTrack DepartureTrack => NewDepartureTrack ?? Track;
    public StationTrack PlannedTrack { get; init; } = default!;
    public StationTrack? NewTrack { get; internal set; }
    public StationTrack? NewDepartureTrack { get; internal set; }
    public CallTime Observed { get; internal set; }

    /// <summary>
    /// When the train was marked as arrived here, in the whole period of operating days (see
    /// <see cref="OperatingTime.InPeriod"/>); null until then, or when the clock's time was not known.
    /// </summary>
    public TimeSpan? ArrivedAt { get; internal set; }

    /// <summary>
    /// When the train was marked as departed from here, in the whole period of operating days (see
    /// <see cref="OperatingTime.InPeriod"/>); null until then, or when the clock's time was not known.
    /// </summary>
    public TimeSpan? DepartedAt { get; internal set; }
    public bool IsArrival { get; init; } = true;
    public bool IsDeparture { get; init; } = true;

    /// <summary>
    /// True when the train is a passenger train that stops here for passengers to get on and off.
    /// </summary>
    public bool IsPassengerStop { get; init; }
    public int SequenceNumber { get; init; }
    public override string ToString() =>
        $"{At.Signature} track {PlannedTrack} arr {Scheduled.ArrivalTime:t} dep {Scheduled.DepartureTime:t}";

    /// <summary>
    /// Applies observed times from state persistence.
    /// </summary>
    public void ApplyObserved(CallTime observed) => Observed = observed;
}
