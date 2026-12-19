namespace Tellurian.Trains.Dispatch.Data.Timetable;

/// <summary>A timetable stretch, a route through the layout shown as one graphical timetable, in a <see cref="LayoutMap"/>.</summary>
/// <param name="Id">The id the lines of the topology refer to it by.</param>
/// <param name="Number">The stretch's number.</param>
/// <param name="Description">What the stretch is called.</param>
/// <param name="Color">The colour of the stretch, as a CSS colour.</param>
public sealed record LayoutMapStretch(int Id, string Number, string Description, string Color);
