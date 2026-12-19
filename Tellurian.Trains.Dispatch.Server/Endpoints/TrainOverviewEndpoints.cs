using Microsoft.Extensions.Options;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

public static class TrainOverviewEndpoints
{
    public static IEndpointRouteBuilder MapTrainOverviewEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/trains/overview", GetTrainOverview)
            .WithTags("Trains")
            .WithName("GetTrainOverview")
            .WithSummary("Get where every active train is as the GUI shows it, on a map and in a list, in the browser's language (Accept-Language): stretches is the ids of the timetable stretches to show, such as 1,5; without it, the whole layout")
            .Produces<TrainOverviewDisplayData>();

        return app;
    }

    private static Task<IResult> GetTrainOverview(
        string? stretches,
        HttpRequest request,
        IBroker broker,
        IBrokerDataProvider dataProvider,
        IClock clock,
        BrokerLock brokerLock,
        IOptions<TrainOverviewSettings> settings,
        CancellationToken cancellationToken) =>
        brokerLock.RunAsync(async () =>
        {
            var map = await dataProvider.GetLayoutMapAsync(cancellationToken);
            return Results.Ok(broker.ToOverviewDisplayData(clock.Reading, map, stretches, settings.Value, Translations.For(null, request.BrowserLanguages)));
        }, cancellationToken);
}
