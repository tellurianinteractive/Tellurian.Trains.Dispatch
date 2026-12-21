namespace Tellurian.Trains.Dispatch;

/// <summary>
/// How it is with a <see cref="LineAgreement"/>, seen from one of the two stations.
/// </summary>
public enum LineAgreementState
{
    /// <summary>Every train is requested and accepted.</summary>
    None,

    /// <summary>The station has proposed it, and waits for the neighbour's answer.</summary>
    Proposed,

    /// <summary>The neighbour has proposed it, and waits for the station's answer.</summary>
    ProposedByNeighbour,

    /// <summary>Trains depart without a request.</summary>
    Agreed
}
