using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch;

/// <summary>
/// Whether the dispatchers at both ends of a double track line have agreed that trains depart without being requested and
/// accepted, in both directions, seen from one of the stations. One train at a time still has each track, and a train on
/// the other track than its own is still requested.
/// </summary>
/// <param name="Station">The station it is seen from.</param>
/// <param name="Neighbour">The station at the other end of the line.</param>
/// <param name="State">How it is with the agreement.</param>
public sealed record LineAgreement(Station Station, Station Neighbour, LineAgreementState State)
{
    /// <summary>What the station's dispatcher can do about it now.</summary>
    public IReadOnlyList<LineAgreementAction> Actions => State switch
    {
        LineAgreementState.None => [LineAgreementAction.Propose],
        LineAgreementState.ProposedByNeighbour => [LineAgreementAction.Accept, LineAgreementAction.Reject],
        LineAgreementState.Proposed or LineAgreementState.Agreed => [LineAgreementAction.Revoke],
        _ => [],
    };
}
