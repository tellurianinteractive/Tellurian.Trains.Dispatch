namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A timetable stretch to show or not, or the whole layout, in the overview of trains.</summary>
/// <param name="Value">The value to put in the page address to make this choice: the stretches shown after it is turned
/// on or off; null to show the whole layout.</param>
/// <param name="Text">The stretch's number and description.</param>
/// <param name="Color">The stretch's colour on the map; null for the whole layout.</param>
/// <param name="IsSelected">True when it is chosen now.</param>
public sealed record StretchChoiceData(string? Value, string Text, string? Color, bool IsSelected);
