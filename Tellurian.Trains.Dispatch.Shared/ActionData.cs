namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Represents a HATEOAS action link for executing dispatch or train actions.
/// Clients follow the href without constructing URLs themselves.
/// </summary>
public record ActionData(string Name, string DisplayName, string Href)
{
    /// <summary>
    /// For a pass action, the name of the signal-controlled place the train passes; otherwise null.
    /// Lets a client show the action in its own language.
    /// </summary>
    public string? Target { get; init; }
}
