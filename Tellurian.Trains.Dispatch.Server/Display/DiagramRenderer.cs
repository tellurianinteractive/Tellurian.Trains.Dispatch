using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Diagrams.Components;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Makes a diagram into SVG here, so that the GUI only shows it and needs nothing of what it is made of.
internal sealed class DiagramRenderer(IServiceProvider services, ILoggerFactory loggerFactory)
{
    public async Task<string> ToSvgAsync(Diagram diagram, string label)
    {
        await using var renderer = new HtmlRenderer(services, loggerFactory);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(DiagramView.Diagram)] = diagram,
            ["role"] = "img",
            ["aria-label"] = label,
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<DiagramView>(parameters)).ToHtmlString());
    }
}
