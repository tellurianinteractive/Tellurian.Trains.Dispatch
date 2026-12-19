using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Diagrams;

/// <summary>The styles for showing trains as they run.</summary>
public static class DispatchDiagramStyles
{
    /// <summary>The look of an EBICOS 900 display: on dark, with the states of sections and the trains.</summary>
    public static IDiagramStyle Ebicos900 { get; } = new EbicosStyle();

    /// <summary>
    /// The same look, for drawing a part of a topology: trains that leave the part, or come into it, have their arrows the
    /// way the places beyond it are.
    /// </summary>
    /// <param name="whole">The topology that a part of is drawn.</param>
    public static IDiagramStyle Ebicos900PartOf(LayoutTopology whole) => new EbicosStyle(whole);

    /// <summary>Where the numbers of the trains are in a diagram drawn in the EBICOS 900 style.</summary>
    /// <param name="topology">The topology that was drawn.</param>
    /// <param name="content">The content that was drawn.</param>
    /// <param name="whole">The topology that a part of was drawn; null when all of it was.</param>
    public static IReadOnlyList<TrainArea> TrainAreasOf(LayoutTopology topology, DiagramContent content, LayoutTopology? whole = null) =>
        new EbicosStyle(whole).TrainAreasOf(topology, content);
}
