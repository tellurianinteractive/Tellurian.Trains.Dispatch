namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Whether trains depart without a request on the line to a neighbour, as the GUI shows it.
/// </summary>
public sealed record LineAgreementDisplayData
{
    /// <summary>The name of the station at the other end of the line.</summary>
    public required string Neighbour { get; init; }

    /// <summary>How it is with the agreement.</summary>
    public required string Text { get; init; }

    /// <summary>True when the neighbour waits for an answer.</summary>
    public bool IsWaitingForAnswer { get; init; }

    /// <summary>What the dispatcher can do about it now.</summary>
    public required IReadOnlyList<ButtonData> Buttons { get; init; }
}
