namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A train in a station's list, as the GUI shows it: each text as it is to be shown, the small texts under it in order.</summary>
public sealed record TrainRowData
{
    /// <summary>Identifies the row among the station's rows.</summary>
    public required string Key { get; init; }

    /// <summary>True for an arrival, false for a departure.</summary>
    public required bool IsArrival { get; init; }

    /// <summary>True when the train is delayed.</summary>
    public bool IsDelayed { get; init; }

    /// <summary>The section's dispatch state, by name (DispatchState), for the GUI's styling.</summary>
    public required string DispatchState { get; init; }

    /// <summary>The train's state, by name (TrainState), for the GUI's styling.</summary>
    public required string TrainState { get; init; }

    /// <summary>Arrival or departure in words, for the tooltip.</summary>
    public required string ArrivalOrDeparture { get; init; }

    /// <summary>The scheduled time at the station.</summary>
    public required string Time { get; init; }

    /// <summary>How the train keeps its time, under the time; null when it is not known.</summary>
    public PunctualityData? Punctuality { get; init; }

    /// <summary>Small texts under the time.</summary>
    public IReadOnlyList<string> TimeNotes { get; init; } = [];

    /// <summary>The train.</summary>
    public required string Train { get; init; }

    /// <summary>Small texts under the train.</summary>
    public IReadOnlyList<string> TrainNotes { get; init; } = [];

    /// <summary>Where the train comes from or runs to.</summary>
    public string? OtherEnd { get; init; }

    /// <summary>Small texts under where the train comes from or runs to.</summary>
    public IReadOnlyList<string> OtherEndNotes { get; init; } = [];

    /// <summary>The track at the station, or null.</summary>
    public string? Track { get; init; }

    /// <summary>The tracks the train can be given at the station, the present one included; empty when it cannot be changed.</summary>
    public IReadOnlyList<TrackChoiceData> Tracks { get; init; } = [];

    /// <summary>The state in words.</summary>
    public required string State { get; init; }

    /// <summary>Small texts under the state.</summary>
    public IReadOnlyList<string> StateNotes { get; init; } = [];

    /// <summary>The buttons, in order.</summary>
    public IReadOnlyList<ButtonData> Buttons { get; init; } = [];
}
