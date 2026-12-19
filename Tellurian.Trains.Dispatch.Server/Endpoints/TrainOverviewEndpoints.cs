using System.ComponentModel;
using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

public static class TrainOverviewEndpoints
{
    public static IEndpointRouteBuilder MapTrainOverviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/trains/overview", GetTrainOverviewAsync)
            .WithTags("Trains")
            .WithName("GetTrainOverview")
            .WithSummary("Get where every active train is as the GUI shows it, on a diagram of the tracks as SVG, in the browser's language (Accept-Language): stretches is the ids of the timetable stretches to show, such as 1,5; without it, the whole layout")
            .Produces<TrainOverviewDisplayData>();

        return app;
    }

    private static async Task<IResult> GetTrainOverviewAsync(
        [Description("The ids of the timetable stretches to show, such as 1,5; the whole layout when left out.")] string? stretches,
        HttpRequest request,
        IBroker broker,
        IBrokerDataProvider dataProvider,
        IClock clock,
        BrokerLock brokerLock,
        DiagramRenderer renderer,
        IOptions<TrainOverviewSettings> settings,
        CancellationToken cancellationToken)
    {
        var texts = Translations.For(null, request.BrowserLanguages);
        var (reading, map, shown, diagram) = await brokerLock.RunAsync(async () =>
        {
            var reading = clock.Reading;
            var map = dataProvider is ILayoutMapProvider maps ? await maps.GetLayoutMapAsync(cancellationToken) : null;
            var shown = map is null ? null : new ShownStretches(map, stretches);
            return (reading, map, shown, shown is null ? null : broker.ToTrainDiagram(reading, shown, settings.Value));
        }, cancellationToken);
        var data = diagram?.ToData(await renderer.ToSvgAsync(diagram.Diagram, texts["TrainOverview"]), texts);
        return Results.Ok(reading.ToOverviewDisplayData(map, shown, data, texts));
    }
}
