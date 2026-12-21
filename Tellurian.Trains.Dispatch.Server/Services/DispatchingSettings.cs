namespace Tellurian.Trains.Dispatch.Server.Services;

// The configuration section Dispatching: how trains may be dispatched at the meeting.
public sealed record DispatchingSettings
{
    public const string SectionName = "Dispatching";

    // Whether the dispatchers at both ends of a double track line may agree that trains depart without a request.
    public bool AllowDepartureWithoutRequest { get; init; }
}
