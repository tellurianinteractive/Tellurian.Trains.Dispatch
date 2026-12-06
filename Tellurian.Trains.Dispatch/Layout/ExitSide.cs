namespace Tellurian.Trains.Dispatch.Layout;

/// <summary>
/// The side of a place that a track stretch leaves from, as seen by a viewer standing on the viewing side of the layout:
/// left and right along the line, up (away from the viewer) and down (towards the viewer) for a line leaving across it.
/// </summary>
public enum ExitSide
{
    /// <summary>Not known.</summary>
    Unknown,

    /// <summary>On the viewer's left.</summary>
    Left,

    /// <summary>On the viewer's right.</summary>
    Right,

    /// <summary>On the side away from the viewer.</summary>
    Up,

    /// <summary>On the side towards the viewer.</summary>
    Down,
}
