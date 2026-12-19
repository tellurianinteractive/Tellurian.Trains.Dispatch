using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Diagrams.Components;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Makes a diagram into SVG here, so that the GUI only shows it and needs nothing of what it is made of.
internal sealed class DiagramRenderer(IServiceProvider services, ILoggerFactory loggerFactory)
{
    // The greatest scale the diagram is shown at, for a few stations not to fill a large screen. It is otherwise as large
    // as there is room for, and larger when the page zooms in on it (--zoom).
    private const double GreatestScale = 2;

    public async Task<string> ToSvgAsync(Diagram diagram, string label)
    {
        await using var renderer = new HtmlRenderer(services, loggerFactory);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(DiagramView.Diagram)] = diagram,
            ["role"] = "img",
            ["aria-label"] = label,
            ["style"] = $"max-width: calc({(int)(diagram.Frame.Width * GreatestScale)}px * var(--zoom, 1))",
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<DiagramView>(parameters)).ToHtmlString());
    }
}
