namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Whether trains depart without a request on the double track line to a neighbour, as the dispatchers at both ends agree.
/// </summary>
public sealed record LineAgreementData
{
    /// <summary>The station at the other end of the line.</summary>
    public required PlaceData Neighbour { get; init; }

    /// <summary>
    /// How it is: None (every train is requested), Proposed (by this station), ProposedByNeighbour, or Agreed.
    /// </summary>
    public required string State { get; init; }

    /// <summary>What the dispatcher can do about it now: propose, accept, reject or revoke.</summary>
    public required IReadOnlyList<ActionData> Actions { get; init; }
}
