using Tellurian.Trains.Dispatch.Data.Timetable;
using System.ComponentModel;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

/// <summary>
/// Minimal API endpoints for dispatcher operations.
/// </summary>
public static class DispatcherEndpoints
{
    // Trains ahead in each list, besides the delayed ones, unless the request says otherwise (max: a number, or all).
    private const int DefaultAhead = 10;
    private const string AllAhead = "all";

    /// <summary>
    /// Maps dispatcher endpoints to the application.
    /// </summary>
    public static IEndpointRouteBuilder MapDispatcherEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/dispatchers")
            .WithTags("Dispatchers");

        group.MapGet("", GetDispatchers)
            .WithName("GetDispatchers")
            .WithSummary("List the stations that have a dispatcher")
            .Produces<IEnumerable<DispatcherSummaryData>>();

        group.MapGet("/{id:int}", GetDispatcher)
            .WithName("GetDispatcher")
            .WithSummary("Get a dispatcher with its delayed arrivals and departures and the next ones: max ahead (a number or all, by default 10) in each pane, per station (default), direction or neighbour")
            .Produces<DispatcherData>()
            .Produces<ErrorData>(StatusCodes.Status400BadRequest)
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:int}/display", GetStationDisplay)
            .WithName("GetStationDisplay")
            .WithSummary("Get a station's page as the dispatcher GUI shows it, in the station's language: view all (default), direction or neighbour; max ahead in each list; order flipped to lay the lists out from the other side")
            .Produces<StationDisplayData>()
            .Produces<ErrorData>(StatusCodes.Status400BadRequest)
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:int}/register", GetTrainRegister)
            .WithName("GetTrainRegister")
            .WithSummary("Get a station's train register as the dispatcher GUI shows it, in the station's language: what was done with the trains its dispatcher has a part in, and when, the latest first")
            .Produces<TrainRegisterDisplayData>()
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        group.MapPost("/{id:int}/by-phone", (int id, IBroker broker, IClock clock, BrokerLock brokerLock, DispatchEventService events, CancellationToken cancellationToken) =>
                brokerLock.RunAsync(() => SetDispatchedByPhone(id, true, broker, clock, events, cancellationToken), cancellationToken))
            .WithName("SetDispatchedByPhone")
            .WithSummary("Set a station to be dispatched by phone, having no tablet: the dispatchers at the other end of its lines do its part")
            .Produces<DispatcherSummaryData>()
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}/by-phone", (int id, IBroker broker, IClock clock, BrokerLock brokerLock, DispatchEventService events, CancellationToken cancellationToken) =>
                brokerLock.RunAsync(() => SetDispatchedByPhone(id, false, broker, clock, events, cancellationToken), cancellationToken))
            .WithName("ClearDispatchedByPhone")
            .WithSummary("Set a station to be dispatched with its tablet again")
            .Produces<DispatcherSummaryData>()
            .Produces<ErrorData>(StatusCodes.Status404NotFound);

        return app;
    }

    private static IResult GetDispatchers(IBroker broker)
    {
        var dispatchers = broker.GetDispatchers()
            .OfType<StationDispatcher>()
            .Where(d => d.Station.IsManned)
            .OrderBy(d => d.Name, StringComparer.CurrentCulture)
            .Select(d => d.ToSummaryData())
            .ToList();

        return Results.Ok(dispatchers);
    }

    private static async Task<IResult> SetDispatchedByPhone(int id, bool isDispatchedByPhone, IBroker broker, IClock clock, DispatchEventService events, CancellationToken cancellationToken)
    {
        var result = await broker.SetDispatchedByPhoneAsync(id, isDispatchedByPhone, broker.OperatingTimeFrom(clock.Reading.Time).Value, cancellationToken);
        if (!result.HasValue)
        {
            return Results.NotFound(new ErrorData(result.Error));
        }

        await events.PublishAsync(new DispatcherChangedEvent
        {
            EventType = DispatchEventTypes.DispatcherChanged,
            Timestamp = DateTimeOffset.UtcNow,
            TrainSectionId = 0,
            Train = string.Empty,
            Action = isDispatchedByPhone ? "byphone" : "bytablet",
            AffectedDispatcherIds = [],
            DispatcherId = id,
            IsDispatchedByPhone = isDispatchedByPhone,
        }, cancellationToken);

        var dispatcher = broker.GetDispatchers().OfType<StationDispatcher>().First(d => d.Id == id);
        return Results.Ok(dispatcher.ToSummaryData());
    }

    private static Task<IResult> GetDispatcher(int id, [Description("How many trains ahead to give in each pane, besides every delayed one: a number, 1 or more, or all. 10 when left out.")] string? max, [Description("What a pane is: station (when left out), direction or neighbour.")] string? per, HttpRequest request, IBroker broker, IBrokerDataProvider dataProvider, IClock clock, BrokerLock brokerLock, CancellationToken cancellationToken) =>
        brokerLock.RunAsync(() => DispatcherOf(id, max, per, request, broker, dataProvider, clock, cancellationToken), cancellationToken);

    private static async Task<IResult> DispatcherOf(int id, string? max, string? per, HttpRequest request, IBroker broker, IBrokerDataProvider dataProvider, IClock clock, CancellationToken cancellationToken)
    {
        if (TrainsAheadOf(max) is not { } maxAhead)
        {
            return Results.BadRequest(new ErrorData($"max must be a number of trains, 1 or more, or {AllAhead}."));
        }
        if (PanesOf(per) is not { } panes)
        {
            return Results.BadRequest(new ErrorData("per must be station, direction or neighbour."));
        }

        var dispatcher = broker.GetDispatchers()
            .OfType<StationDispatcher>()
            .FirstOrDefault(d => d.Id == id);

        if (dispatcher is null)
        {
            return Results.NotFound(new ErrorData($"Dispatcher with id {id} not found"));
        }

        var reading = clock.Reading;
        var now = broker.OperatingTimeFrom(reading.Time);
        var topology = dataProvider is ILayoutMapProvider maps ? (await maps.GetLayoutMapAsync(cancellationToken))?.Topology : null;
        return Results.Ok(dispatcher.ToData(reading, now, maxAhead, panes, request.BrowserLanguages, topology));
    }

    private static Task<IResult> GetStationDisplay(int id, [Description("How many trains ahead to give in each pane, besides every delayed one: a number, 1 or more, or all. 10 when left out.")] string? max, [Description("How the trains are put in lists: all (when left out), direction or neighbour.")] string? view, [Description("flipped to lay the lists out as seen from the other side.")] string? order, HttpRequest request, IBroker broker, IBrokerDataProvider dataProvider, IClock clock, BrokerLock brokerLock, CancellationToken cancellationToken) =>
        brokerLock.RunAsync(() => StationDisplayOf(id, max, view, order, request, broker, dataProvider, clock, cancellationToken), cancellationToken);

    private static async Task<IResult> StationDisplayOf(int id, string? max, string? view, string? order, HttpRequest request, IBroker broker, IBrokerDataProvider dataProvider, IClock clock, CancellationToken cancellationToken)
    {
        if (TrainsAheadOf(max) is not { } maxAhead)
        {
            return Results.BadRequest(new ErrorData($"max must be a number of trains, 1 or more, or {AllAhead}."));
        }
        if (StationView.FromQueryValue(view) is not { } stationView)
        {
            return Results.BadRequest(new ErrorData("view must be all, direction or neighbour."));
        }

        var dispatcher = broker.GetDispatchers()
            .OfType<StationDispatcher>()
            .FirstOrDefault(d => d.Id == id);

        if (dispatcher is null)
        {
            return Results.NotFound(new ErrorData($"Dispatcher with id {id} not found"));
        }

        var reading = clock.Reading;
        var now = broker.OperatingTimeFrom(reading.Time);
        var topology = dataProvider is ILayoutMapProvider maps ? (await maps.GetLayoutMapAsync(cancellationToken))?.Topology : null;
        var data = dispatcher.ToData(reading, now, maxAhead, stationView.Panes, request.BrowserLanguages, topology);
        var flipped = string.Equals(order, StationDisplayExtensions.Flipped, StringComparison.OrdinalIgnoreCase);
        return Results.Ok(data.ToDisplayData(stationView, flipped, Translations.For(data.PreferredLanguage, request.BrowserLanguages)));
    }

    private static Task<IResult> GetTrainRegister(int id, HttpRequest request, IBroker broker, IClock clock, BrokerLock brokerLock, CancellationToken cancellationToken) =>
        brokerLock.ReadAsync(() => TrainRegisterOf(id, request, broker, clock), cancellationToken);

    private static IResult TrainRegisterOf(int id, HttpRequest request, IBroker broker, IClock clock) =>
        broker.GetDispatchers().OfType<StationDispatcher>().FirstOrDefault(d => d.Id == id) is { } dispatcher
            ? Results.Ok(dispatcher.ToRegisterDisplayData(clock.Reading, Translations.For(dispatcher.Station.PreferredLanguage, request.BrowserLanguages)))
            : Results.NotFound(new ErrorData($"Dispatcher with id {id} not found"));

    private static Panes? PanesOf(string? per) =>
        string.IsNullOrWhiteSpace(per) ? Panes.Station :
        Enum.TryParse<Panes>(per, ignoreCase: true, out var panes) && Enum.IsDefined(panes) ? panes :
        null;

    private static int? TrainsAheadOf(string? max) =>
        string.IsNullOrWhiteSpace(max) ? DefaultAhead :
        max.Equals(AllAhead, StringComparison.OrdinalIgnoreCase) ? int.MaxValue :
        int.TryParse(max, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) && count > 0 ? count :
        null;
}
