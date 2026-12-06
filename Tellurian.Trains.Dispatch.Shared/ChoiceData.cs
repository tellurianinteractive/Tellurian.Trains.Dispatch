namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A choice in a drop-down: the value to put in the page address, its text, and whether it is the current one.</summary>
public sealed record ChoiceData(string Value, string Text, bool IsSelected);
