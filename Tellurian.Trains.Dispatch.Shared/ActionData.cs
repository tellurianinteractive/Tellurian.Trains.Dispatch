namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Represents a HATEOAS action link for executing dispatch or train actions.
/// Clients follow the href without constructing URLs themselves.
/// </summary>
/// <param name="Name">What the action is, the same in every language, such as "depart".</param>
/// <param name="DisplayName">What to call it for the dispatcher who does it, in the language of their station, such as "Avgått".</param>
/// <param name="Href">Where to post to do it.</param>
public record ActionData(string Name, string DisplayName, string Href)
{
    /// <summary>
    /// For a pass action, the name of the signal-controlled place the train passes; otherwise null.
    /// Lets a client word the action itself.
    /// </summary>
    public string? Target { get; init; }
}
