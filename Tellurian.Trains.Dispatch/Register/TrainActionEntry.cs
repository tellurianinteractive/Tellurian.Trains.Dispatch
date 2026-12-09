namespace Tellurian.Trains.Dispatch.Register;

/// <summary>
/// An action done on a train section, such as a request, a departure or a train canceled.
/// </summary>
public sealed record TrainActionEntry : TrainRegisterEntry
{
    /// <summary>The id of the train section the action was done on.</summary>
    public required int SectionId { get; init; }

    /// <summary>The action.</summary>
    public required DispatchAction Action { get; init; }

    /// <summary>The id of the dispatcher the action was done as.</summary>
    public required int DispatcherId { get; init; }

    /// <summary>For a <see cref="DispatchAction.Pass"/>, the id of the signal-controlled place passed; otherwise null.</summary>
    public int? PassedPlaceId { get; init; }
}
