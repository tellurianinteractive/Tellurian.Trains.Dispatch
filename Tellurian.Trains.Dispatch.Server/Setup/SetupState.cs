namespace Tellurian.Trains.Dispatch.Server.Setup;

// What was set up on the start page when no data source is configured: the plan loaded, and the clock to follow.
// Kept in the setup file, so that the next start uses it.
public sealed record SetupState
{
    public string? PlanName { get; init; }
    public string? PlanDatabasePath { get; init; }
    public string? ClockServerUrl { get; init; }
    public string? ClockName { get; init; }
}
