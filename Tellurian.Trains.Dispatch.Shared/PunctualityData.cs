namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>How a train keeps its time, as the GUI shows it.</summary>
/// <param name="Text">The minutes with their sign: "+2 min" ahead of schedule, "−10 min" behind, "−1:05" from an hour, "±0 min" on time.</param>
/// <param name="Kind">For the GUI's styling: ahead, ontime or behind.</param>
public sealed record PunctualityData(string Text, string Kind);
