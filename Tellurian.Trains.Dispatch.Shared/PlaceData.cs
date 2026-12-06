namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// A place on the layout, such as a station, a junction or the end of a branch.
/// </summary>
/// <param name="Signature">The place's signature (e.g., "A", "Stc").</param>
/// <param name="Name">The place's full name.</param>
/// <param name="HasDispatcher">True for a station with a dispatcher.</param>
public sealed record PlaceData(string Signature, string Name, bool HasDispatcher);
