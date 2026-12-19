namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A place on the map: a circle with its signature.</summary>
/// <param name="X">The horizontal position of the circle's centre.</param>
/// <param name="Y">The vertical position of the circle's centre.</param>
/// <param name="Radius">The radius of the circle.</param>
/// <param name="Signature">The signature.</param>
/// <param name="LabelX">The horizontal position of the signature.</param>
/// <param name="LabelY">The baseline of the signature.</param>
/// <param name="LabelAnchor">Where the signature is anchored, as in SVG: start, middle or end.</param>
public sealed record MapPlaceData(double X, double Y, double Radius, string Signature, double LabelX, double LabelY, string LabelAnchor);
