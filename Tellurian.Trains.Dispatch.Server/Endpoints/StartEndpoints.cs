using Microsoft.Net.Http.Headers;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

// The server's root: a browser going there gets the dispatcher GUI, which asks for HTML; any other client gets the links to
// start from, so it needs to know only the server's address.
public static class StartEndpoints
{
    private const string Html = "text/html";
    private const string GuiPage = "index.html";

    public static IEndpointRouteBuilder MapStartEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/", GetStart)
            .WithTags("Start")
            .WithName("GetStart")
            .WithSummary("Where a client starts: the links to what the server has. A browser, which asks for text/html, gets the dispatcher GUI instead")
            .Produces<StartData>();

        return app;
    }

    private static IResult GetStart(HttpRequest request, HttpResponse response)
    {
        // The same address has two answers, so a cache must keep them apart.
        response.Headers.Append(HeaderNames.Vary, HeaderNames.Accept);
        return request.AsksForHtml ? Results.File(GuiPage, Html) : Results.Ok(Start);
    }

    private static StartData Start { get; } = new()
    {
        Stations = "/api/v1/dispatchers",
        TrainOverview = "/api/v1/trains/overview",
        Events = "/api/v1/events",
        Texts = "/api/v1/texts",
        Setup = "/api/v1/setup",
        Description = ApiDescriptionExtensions.Path,
    };

    extension(HttpRequest request)
    {
        private bool AsksForHtml =>
            request.GetTypedHeaders().Accept.Any(type => type.MediaType.Equals(Html, StringComparison.OrdinalIgnoreCase));
    }
}
