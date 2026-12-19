namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>What is told about a train in the overview: each text as it is to be shown.</summary>
/// <param name="Operator">The name of the company that operates the train.</param>
/// <param name="Identity">The train's prefix, number and suffix.</param>
/// <param name="Destination">Where the train ends its run.</param>
/// <param name="Punctuality">How the train keeps its time, in words.</param>
public sealed record TrainInfoData(string Operator, string Identity, string Destination, string Punctuality);
