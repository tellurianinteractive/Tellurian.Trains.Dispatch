namespace Tellurian.Trains.Dispatch.Data.Timetable;

/// <summary>Gives the track of the layout, for showing where the trains are.</summary>
public interface ILayoutMapProvider
{
    /// <summary>Gets the track of the layout, or null when none is known.</summary>
    Task<LayoutMap?> GetLayoutMapAsync(CancellationToken cancellationToken = default);
}
