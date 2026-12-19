namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A train on the map: a box with its number, at the place it is or midway between the two it is between.</summary>
public sealed record MapTrainData
{
    /// <summary>Identifies the train: its id.</summary>
    public required int Key { get; init; }

    /// <summary>The left edge of the box.</summary>
    public required double X { get; init; }

    /// <summary>The top edge of the box.</summary>
    public required double Y { get; init; }

    /// <summary>The width of the box.</summary>
    public required double Width { get; init; }

    /// <summary>The height of the box.</summary>
    public required double Height { get; init; }

    /// <summary>The train's number, with an arrow the way it runs when it is on its way: on the line, or at a place along its run.</summary>
    public required string Text { get; init; }

    /// <summary>The train, where it is and where it runs to, for a tooltip.</summary>
    public required string Title { get; init; }

    /// <summary>True when the train is on the line between two places, false when it is at a place.</summary>
    public required bool IsOnLine { get; init; }

    /// <summary>True when the train is late.</summary>
    public bool IsDelayed { get; init; }
}
