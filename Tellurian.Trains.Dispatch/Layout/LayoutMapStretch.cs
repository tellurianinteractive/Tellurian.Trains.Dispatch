namespace Tellurian.Trains.Dispatch.Layout;

/// <summary>A timetable stretch, a route through the layout shown as one graphical timetable, in a <see cref="LayoutMap"/>.</summary>
/// <param name="Id">The id of the timetable stretch.</param>
/// <param name="Number">The number it is known by, such as "1".</param>
/// <param name="Description">What the route is, such as "Main line"; may be empty.</param>
/// <param name="Color">Its colour, as a CSS colour.</param>
public sealed record LayoutMapStretch(int Id, string Number, string Description, string Color);
