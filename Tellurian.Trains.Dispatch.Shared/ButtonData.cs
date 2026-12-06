namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A button for an action, as the GUI shows it.</summary>
public sealed record ButtonData
{
    /// <summary>The action's text, for the tooltip and screen readers.</summary>
    public required string Text { get; init; }

    /// <summary>A short text beside the icon, or null.</summary>
    public string? Label { get; init; }

    /// <summary>The action to take; its name tells the GUI which icon and style the button has.</summary>
    public required ActionData Action { get; init; }
}
