namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// The result of loading a plan on the start page.
/// </summary>
public sealed record SetupResultData
{
    /// <summary>Whether the plan was loaded.</summary>
    public required bool Success { get; init; }

    /// <summary>Why the plan was not loaded, or null.</summary>
    public string? Error { get; init; }

    /// <summary>The setup after loading, or null when it failed.</summary>
    public SetupData? Setup { get; init; }
}
