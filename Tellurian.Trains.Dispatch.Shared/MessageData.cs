namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A message to show, with its severity: error or notice.</summary>
public sealed record MessageData(string Text, string Severity);
