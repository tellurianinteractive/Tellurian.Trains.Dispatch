namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// The setup on the start page (<c>/api/v1/setup</c>): whether a timetable is loaded or can be loaded, and the clock to follow.
/// </summary>
public sealed record SetupData
{
    /// <summary>True when a timetable is loaded, from a configured data source or uploaded.</summary>
    public bool IsPlanLoaded { get; init; }

    /// <summary>True when a plan file can be uploaded: no data source is configured and no plan is loaded yet.</summary>
    public bool CanLoadPlan { get; init; }

    /// <summary>The name of the uploaded plan, or null.</summary>
    public string? PlanName { get; init; }

    /// <summary>The address of the clock's server, or null when not set.</summary>
    public string? ClockServerUrl { get; init; }

    /// <summary>The name of the clock on its server, or null when not set.</summary>
    public string? ClockName { get; init; }
}
