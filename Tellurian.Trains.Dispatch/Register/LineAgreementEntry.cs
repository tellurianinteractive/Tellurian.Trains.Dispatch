namespace Tellurian.Trains.Dispatch.Register;

/// <summary>
/// What a dispatcher did about trains departing without a request on the line to a neighbour; see <see cref="LineAgreement"/>.
/// </summary>
public sealed record LineAgreementEntry : TrainRegisterEntry
{
    /// <summary>The id of the dispatcher who did it.</summary>
    public required int DispatcherId { get; init; }

    /// <summary>The id of the station at the other end of the line.</summary>
    public required int NeighbourId { get; init; }

    /// <summary>What was done.</summary>
    public required LineAgreementAction Action { get; init; }
}
