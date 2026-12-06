namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// The dispatcher GUI's texts in one language, by their keys: the station's language, or the browser's when the
/// station has none.
/// </summary>
public sealed record TextsData
{
    /// <summary>The two-letter code of the language the texts are in.</summary>
    public required string Language { get; init; }

    /// <summary>The texts, by their keys.</summary>
    public required IReadOnlyDictionary<string, string> Texts { get; init; }
}
