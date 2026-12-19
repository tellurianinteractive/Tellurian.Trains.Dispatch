namespace Tellurian.Trains.Dispatch.Server.Simulation;

// The configuration section Simulator, used with "Clock": { "Source": "Simulator" }.
public sealed record SimulatorSettings
{
    public const string SectionName = "Simulator";

    // How many times faster than real time the clock runs.
    public double Speed { get; init; } = 10;

    // Stations, by signature or name, that people dispatch: the simulator does nothing for them, and waits for them.
    public IReadOnlyList<string> StationsLeftToPeople { get; init; } = [];

    // How long before its departure a train starting at a station is manned, in fast clock minutes.
    public int MinutesManningBeforeDeparture { get; init; } = 15;

    // How long before the train is ready to depart it is requested from the station ahead, in fast clock minutes.
    public int MinutesRequestingBeforeDeparture { get; init; } = 5;

    // The least a train takes at a station before it departs again, also when it only passes, in fast clock minutes.
    public int MinimumMinutesAtStation { get; init; } = 1;

    // The same for a passenger train that stops where passengers get on and off.
    public int MinimumMinutesForPassengers { get; init; } = 2;

    // How long, in metres, a station track must be for two trains to be on it. One whose length is not known has room for one.
    public int MetresForTwoTrains { get; init; } = 5;

    // The chance, from 0 to 1, that a train starts late; half of it that it loses time on a section of the line.
    public double DelayChance { get; init; } = 0.2;

    // The most a train starts late, in fast clock minutes; on the line, half of it.
    public int MaxDelayMinutes { get; init; } = 10;

    // The chance, from 0 to 1, that a freight train starts early; one that does not may start late as any train.
    // Passenger trains never depart early.
    public double FreightEarlyChance { get; init; } = 0.3;

    // The most a freight train starts early, in fast clock minutes; it stays as early, keeping its time at the stations.
    public int FreightMaxEarlyMinutes { get; init; } = 10;

    // The same seed gives the same delays; none gives new ones at each start.
    public int? Seed { get; init; }
}
