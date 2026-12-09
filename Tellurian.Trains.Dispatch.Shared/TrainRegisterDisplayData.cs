namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// A station's train register as the dispatcher GUI shows it, laid out and worded by the server in the station's
/// language: what was done with the trains the station dispatches, and when, the latest first.
/// </summary>
public sealed record TrainRegisterDisplayData
{
    /// <summary>The dispatcher's id.</summary>
    public required int Id { get; init; }

    /// <summary>The station's signature.</summary>
    public required string Signature { get; init; }

    /// <summary>The station's name.</summary>
    public required string StationName { get; init; }

    /// <summary>The language the texts are in, the station's preferred language; null when it has none.</summary>
    public string? PreferredLanguage { get; init; }

    /// <summary>The href of the server-sent events that tell when the register is to be reloaded.</summary>
    public required string Events { get; init; }

    /// <summary>The clock, or null while its time is not known.</summary>
    public ClockDisplayData? Clock { get; init; }

    /// <summary>The entries, the latest first.</summary>
    public required IReadOnlyList<TrainRegisterRowData> Rows { get; init; }
}
