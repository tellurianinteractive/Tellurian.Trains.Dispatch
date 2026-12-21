namespace Tellurian.Trains.Dispatch;

/// <summary>
/// What a dispatcher does about a <see cref="LineAgreement"/> with a neighbour.
/// </summary>
public enum LineAgreementAction
{
    /// <summary>Propose that trains depart without a request.</summary>
    Propose,

    /// <summary>Accept what the neighbour has proposed.</summary>
    Accept,

    /// <summary>Reject what the neighbour has proposed.</summary>
    Reject,

    /// <summary>End the agreement, which either dispatcher can do, or take back one's own proposal.</summary>
    Revoke
}
