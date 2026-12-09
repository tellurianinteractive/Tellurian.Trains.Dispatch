namespace Tellurian.Trains.Dispatch.Register;

/// <summary>
/// A station set to be dispatched by phone, or with its tablet again (see <see cref="Trains.Station.IsDispatchedByPhone"/>).
/// </summary>
public sealed record DispatchedByPhoneEntry : TrainRegisterEntry
{
    /// <summary>The id of the station.</summary>
    public required int StationId { get; init; }

    /// <summary>True when set to be dispatched by phone, false when with its tablet again.</summary>
    public required bool IsDispatchedByPhone { get; init; }
}
