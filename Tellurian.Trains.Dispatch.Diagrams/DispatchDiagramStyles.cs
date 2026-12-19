using Tellurian.Trains.Models.Diagrams;

namespace Tellurian.Trains.Dispatch.Diagrams;

/// <summary>The styles for showing trains as they run.</summary>
public static class DispatchDiagramStyles
{
    /// <summary>The look of an EBICOS 900 display: on dark, with the states of sections and the trains.</summary>
    public static IDiagramStyle Ebicos900 { get; } = new EbicosStyle();
}
