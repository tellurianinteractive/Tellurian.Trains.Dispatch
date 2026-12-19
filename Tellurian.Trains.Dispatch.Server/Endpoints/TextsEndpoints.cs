using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

// The dispatcher GUI's texts, in one language: a station's, or the browser's when the station has none or for pages
// without a station. Any client of the API can word its pages with them.
public static class TextsEndpoints
{
    public static IEndpointRouteBuilder MapTextsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/texts", GetTexts)
            .WithTags("Texts")
            .WithName("GetTexts")
            .WithSummary("Get the GUI's texts in the language chosen for this browser, or else the one it asks for (Accept-Language)")
            .Produces<TextsData>();

        app.MapPost("/api/v1/texts/language/{language}", SetLanguage)
            .WithTags("Texts")
            .WithName("SetLanguage")
            .WithSummary("Choose the language of the pages without a station, such as sv, for this browser: kept in a cookie")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        app.MapGet("/api/v1/dispatchers/{id:int}/texts", GetStationTexts)
            .WithTags("Texts")
            .WithName("GetStationTexts")
            .WithSummary("Get the GUI's texts in the station's language, or the browser's when the station has none")
            .Produces<TextsData>()
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult GetTexts(HttpRequest request) =>
        Results.Ok(Translations.For(null, request.BrowserLanguages).ToData());

    private static IResult SetLanguage(string language, HttpResponse response) =>
        response.TryKeepLanguage(language) ? Results.NoContent() : Results.NotFound(new ErrorData($"There are no texts in {language}"));

    private static IResult GetStationTexts(int id, HttpRequest request, IBroker broker) =>
        broker.GetDispatchers().OfType<StationDispatcher>().FirstOrDefault(d => d.Id == id) is { } dispatcher
            ? Results.Ok(Translations.For(dispatcher.Station.PreferredLanguage, request.BrowserLanguages).ToData())
            : Results.NotFound(new ErrorData($"Dispatcher with id {id} not found"));

    extension(Translations texts)
    {
        private TextsData ToData() => new() { Language = texts.Language, Texts = texts.All() };
    }
}
