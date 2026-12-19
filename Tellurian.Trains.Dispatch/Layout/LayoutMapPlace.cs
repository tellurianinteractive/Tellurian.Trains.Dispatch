namespace Tellurian.Trains.Dispatch.Layout;

/// <summary>A place in a <see cref="LayoutMap"/>.</summary>
/// <param name="PlaceId">The id of the <see cref="OperationPlace"/>.</param>
/// <param name="Signature">The signature to label it with.</param>
/// <param name="X">The horizontal position of its centre.</param>
/// <param name="Y">The vertical position of its centre.</param>
/// <param name="LabelX">The horizontal position of its label.</param>
/// <param name="LabelY">The baseline of its label.</param>
/// <param name="LabelAnchor">Where the label is anchored, as in SVG: start, middle or end.</param>
public sealed record LayoutMapPlace(int PlaceId, string Signature, double X, double Y, double LabelX, double LabelY, string LabelAnchor);
