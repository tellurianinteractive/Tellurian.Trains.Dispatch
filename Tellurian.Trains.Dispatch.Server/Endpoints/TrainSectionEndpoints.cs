using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

/// <summary>
/// Minimal API endpoints for train section actions.
/// </summary>
public static class TrainSectionEndpoints
{
    /// <summary>
    /// Maps train section endpoints to the application.
    /// </summary>
    public static IEndpointRouteBuilder MapTrainSectionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/train-sections")
            .WithTags("Train Sections");

        group.MapPost("/{id:int}/actions/{action}", ExecuteAction)
            .WithName("ExecuteAction")
            .WithSummary("Execute a dispatch or train action")
            .Produces<ActionResultData>()
            .Produces<ActionResultData>(StatusCodes.Status400BadRequest)
            .Produces<ActionResultData>(StatusCodes.Status404NotFound);

        group.MapPost("/{id:int}/actions/pass/{controlPointIndex:int}", ExecutePassAction)
            .WithName("ExecutePassAction")
            .WithSummary("Execute a pass action through a signal-controlled place")
            .Produces<ActionResultData>()
            .Produces<ActionResultData>(StatusCodes.Status400BadRequest)
            .Produces<ActionResultData>(StatusCodes.Status404NotFound);

        group.MapTrackChange("arrival", isAtDeparture: false)
            .WithName("ChangeArrivalTrack")
            .WithSummary("Have the train arrive at another track of the station; it also departs from there, unless its departure has been changed on its own");

        group.MapTrackChange("departure", isAtDeparture: true)
            .WithName("ChangeDepartureTrack")
            .WithSummary("Have the train depart from another track of the station than it arrives at, as after shunting");

        return app;
    }

    // Finding, checking and executing the action, and publishing it, is done under the broker's lock, so two
    // dispatchers acting at the same moment cannot both take what only one may have.
    private static Task<IResult> ExecuteAction(
        int id,
        string action,
        HttpRequest request,
        IBroker broker,
        BrokerLock brokerLock,
        IClock clock,
        DispatchEventService eventService,
        CancellationToken cancellationToken) =>
        brokerLock.RunAsync(() => ExecuteActionLocked(id, action, request, broker, clock, eventService, cancellationToken), cancellationToken);

    private static async Task<IResult> ExecuteActionLocked(
        int id,
        string action,
        HttpRequest request,
        IBroker broker,
        IClock clock,
        DispatchEventService eventService,
        CancellationToken cancellationToken)
    {
        // Find the train section
        var section = broker.TrainSections.FirstOrDefault(s => s.Id == id);
        if (section is null)
        {
            return Results.NotFound(new ActionResultData
            {
                Success = false,
                Error = $"Train section with id {id} not found"
            });
        }

        // Parse the action name
        if (!Enum.TryParse<DispatchAction>(action, ignoreCase: true, out var dispatchAction))
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = $"Invalid action: {action}"
            });
        }

        // Find a dispatcher that can perform this action
        var availableActions = GetAllAvailableActions(broker, section);
        var actionContext = availableActions.FirstOrDefault(a => a.Action == dispatchAction);

        if (actionContext is null)
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = $"Action '{action}' is not available for train section {id}"
            });
        }

        // Execute the action, entered in the train register with the clock's time
        var result = await broker.ExecuteAsync(actionContext, broker.OperatingTimeFrom(clock.Reading.Time).Value, cancellationToken);

        if (!result.HasValue)
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = result.Error
            });
        }

        // Publish event
        await eventService.PublishAsync(actionContext, cancellationToken);

        // Return the updated section
        var updatedActions = GetAllAvailableActions(broker, section);
        return Results.Ok(new ActionResultData
        {
            Success = true,
            TrainSection = section.ToData(updatedActions, request.BrowserLanguages)
        });
    }

    // Finding, checking and executing the action, and publishing it, is done under the broker's lock, so two
    // dispatchers acting at the same moment cannot both take what only one may have.
    private static Task<IResult> ExecutePassAction(
        int id,
        int controlPointIndex,
        HttpRequest request,
        IBroker broker,
        BrokerLock brokerLock,
        IClock clock,
        DispatchEventService eventService,
        CancellationToken cancellationToken) =>
        brokerLock.RunAsync(() => ExecutePassActionLocked(id, controlPointIndex, request, broker, clock, eventService, cancellationToken), cancellationToken);

    private static async Task<IResult> ExecutePassActionLocked(
        int id,
        int controlPointIndex,
        HttpRequest request,
        IBroker broker,
        IClock clock,
        DispatchEventService eventService,
        CancellationToken cancellationToken)
    {
        // Find the train section
        var section = broker.TrainSections.FirstOrDefault(s => s.Id == id);
        if (section is null)
        {
            return Results.NotFound(new ActionResultData
            {
                Success = false,
                Error = $"Train section with id {id} not found"
            });
        }

        // Get the control point at the specified index
        var controlPoints = section.IntermediateControlPoints.ToList();
        if (controlPointIndex < 0 || controlPointIndex >= controlPoints.Count)
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = $"Invalid control point index: {controlPointIndex}"
            });
        }

        var passTarget = controlPoints[controlPointIndex];

        // Find a dispatcher that can perform this pass action
        var availableActions = GetAllAvailableActions(broker, section);
        var actionContext = availableActions.FirstOrDefault(a =>
            a.Action == DispatchAction.Pass &&
            a.PassTarget?.Id == passTarget.Id);

        if (actionContext is null)
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = $"Pass action for control point '{passTarget.Name}' is not available"
            });
        }

        // Execute the action, entered in the train register with the clock's time
        var result = await broker.ExecuteAsync(actionContext, broker.OperatingTimeFrom(clock.Reading.Time).Value, cancellationToken);

        if (!result.HasValue)
        {
            return Results.BadRequest(new ActionResultData
            {
                Success = false,
                Error = result.Error
            });
        }

        // Publish event
        await eventService.PublishAsync(actionContext, cancellationToken);

        // Return the updated section
        var updatedActions = GetAllAvailableActions(broker, section);
        return Results.Ok(new ActionResultData
        {
            Success = true,
            TrainSection = section.ToData(updatedActions, request.BrowserLanguages)
        });
    }

    private static RouteHandlerBuilder MapTrackChange(this RouteGroupBuilder group, string at, bool isAtDeparture) =>
        group.MapPost($"/{{id:int}}/tracks/{at}/{{track}}",
                (int id, string track, HttpRequest request, IBroker broker, BrokerLock brokerLock, IClock clock, DispatchEventService eventService, CancellationToken cancellationToken) =>
                    brokerLock.RunAsync(() => ChangeTrackLocked(id, track, isAtDeparture, request, broker, clock, eventService, cancellationToken), cancellationToken))
            .Produces<ActionResultData>()
            .Produces<ActionResultData>(StatusCodes.Status400BadRequest)
            .Produces<ActionResultData>(StatusCodes.Status404NotFound);

    private static async Task<IResult> ChangeTrackLocked(
        int id,
        string track,
        bool isAtDeparture,
        HttpRequest request,
        IBroker broker,
        IClock clock,
        DispatchEventService eventService,
        CancellationToken cancellationToken)
    {
        if (broker.TrainSections.FirstOrDefault(s => s.Id == id) is not { } section)
            return Results.NotFound(Failed($"Train section with id {id} not found"));
        var place = isAtDeparture ? section.From : section.To;
        if (place.Tracks.FirstOrDefault(t => t.Number == track) is not { } newTrack)
            return Results.BadRequest(Failed($"{place.Name} has no track {track}"));
        if ((isAtDeparture ? section.DepartureTrackDispatcher : section.ArrivalTrackDispatcher) is not { } dispatcher)
            return Results.BadRequest(Failed($"The track of the train at {place.Name} cannot be changed now"));

        var result = await broker.ChangeTrackAsync(section, isAtDeparture, newTrack, dispatcher, broker.OperatingTimeFrom(clock.Reading.Time).Value, cancellationToken);
        if (!result.HasValue) return Results.BadRequest(Failed(result.Error));

        await eventService.PublishAsync(new TrackChangedEvent
        {
            EventType = DispatchEventTypes.TrackChanged,
            Timestamp = DateTimeOffset.UtcNow,
            TrainSectionId = section.Id,
            Train = section.Departure.Train.ToDisplayString(),
            Action = "ChangeTrack",
            AffectedDispatcherIds = [.. section.Dispatchers.Append(dispatcher).Select(d => d.Id).Distinct()],
            IsDeparture = isAtDeparture,
            Track = newTrack.Number,
        }, cancellationToken);
        return Results.Ok(new ActionResultData { Success = true, TrainSection = section.ToData(GetAllAvailableActions(broker, section), request.BrowserLanguages) });
    }

    private static ActionResultData Failed(string? error) => new() { Success = false, Error = error };

    private static IEnumerable<ActionContext> GetAllAvailableActions(IBroker broker, TrainSection section) =>
        broker.GetDispatchers()
            .SelectMany(d => broker.GetActionsFor(section, d))
            .DistinctBy(a => (a.Action, a.PassTarget?.Id));
}
