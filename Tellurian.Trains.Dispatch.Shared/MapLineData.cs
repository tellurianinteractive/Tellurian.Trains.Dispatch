namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A line on the map: a track, or dashes over it in the colour of another timetable stretch sharing it.</summary>
/// <param name="X1">Where the line starts, horizontally.</param>
/// <param name="Y1">Where the line starts, vertically.</param>
/// <param name="X2">Where the line ends, horizontally.</param>
/// <param name="Y2">Where the line ends, vertically.</param>
/// <param name="Width">The width of the line.</param>
/// <param name="Color">The colour, as a CSS colour.</param>
/// <param name="Dashes">The pattern of dashes as in SVG, or null for a whole line.</param>
/// <param name="DashOffset">Where in the pattern the dashes start.</param>
public sealed record MapLineData(double X1, double Y1, double X2, double Y2, double Width, string Color, string? Dashes = null, double DashOffset = 0);
