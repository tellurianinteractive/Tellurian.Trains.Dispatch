using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Diagrams.Components;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Makes a diagram into SVG here, so that the GUI only shows it and needs nothing of what it is made of.
internal sealed class DiagramRenderer(IServiceProvider services, ILoggerFactory loggerFactory)
{
    // The least scale the diagram is shown at, for train numbers to be legible on a small screen, where it is scrolled.
    private const double LeastScale = 0.7;

    public async Task<string> ToSvgAsync(Diagram diagram, string label)
    {
        await using var renderer = new HtmlRenderer(services, loggerFactory);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(DiagramView.Diagram)] = diagram,
            ["role"] = "img",
            ["aria-label"] = label,
            ["style"] = $"min-width: {(int)(diagram.Frame.Width * LeastScale)}px",
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<DiagramView>(parameters)).ToHtmlString());
    }
}
