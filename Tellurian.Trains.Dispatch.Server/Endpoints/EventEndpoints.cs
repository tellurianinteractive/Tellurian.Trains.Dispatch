using Microsoft.AspNetCore.Http.HttpResults;
using System.ComponentModel;
using System.Net.ServerSentEvents;
using System.Text.Json;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

/// <summary>
/// Minimal API endpoints for Server-Sent Events (SSE).
/// </summary>
public static class EventEndpoints
{
    // Sent as soon as a client subscribes. The response, headers included, is not sent before the first event,
    // and a client such as the browser's EventSource only knows the stream is open when it is.
    public const string ConnectedEventType = "connected";

    /// <summary>
    /// Maps event endpoints to the application.
    /// </summary>
    public static IEndpointRouteBuilder MapEventEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/events", GetEvents)
            .WithName("GetEvents")
            .WithTags("Events")
            .WithSummary("Subscribe to real-time dispatch events via Server-Sent Events: the data of each is one of the events, as JSON; the first, connected, has no data")
            .Produces<string>(StatusCodes.Status200OK, contentType: "text/event-stream");

        return app;
    }

    private static ServerSentEventsResult<string> GetEvents(
        [Description("The dispatcher to get events for; every event when left out.")] int? dispatcherId,
        DispatchEventService eventService,
        CancellationToken cancellationToken)
    {
        return TypedResults.ServerSentEvents(
            ToSseItems(eventService.GetEventsAsync(dispatcherId, cancellationToken)));
    }

    private static async IAsyncEnumerable<SseItem<string>> ToSseItems(
        IAsyncEnumerable<DispatchEvent> events)
    {
        yield return new SseItem<string>(string.Empty, ConnectedEventType);
        await foreach (var evt in events)
        {
            // Serialized as its own type, so that the properties of each kind of event are included.
            yield return new SseItem<string>(JsonSerializer.Serialize(evt, evt.GetType(), DispatchJsonContext.Default));
        }
    }
}
