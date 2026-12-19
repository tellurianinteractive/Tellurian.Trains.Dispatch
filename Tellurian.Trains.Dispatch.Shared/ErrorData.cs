namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>Why a request could not be answered, in English.</summary>
/// <param name="Error">The reason; null when none is given.</param>
public sealed record ErrorData(string? Error);
