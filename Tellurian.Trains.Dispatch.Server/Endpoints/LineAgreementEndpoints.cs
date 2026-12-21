using System.ComponentModel;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

// The dispatchers at both ends of a double track line agree that trains depart without a request.
public static class LineAgreementEndpoints
{
    public static IEndpointRouteBuilder MapLineAgreementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/dispatchers/{id:int}/lines/{neighbourId:int}/without-request/{action}", ExecuteAction)
            .WithTags("Dispatchers")
            .WithName("ExecuteLineAgreementAction")
            .WithSummary("Propose, accept, reject or revoke that trains depart without a request on the double track line to a neighbour, where the server allows it")
            .Produces<ActionResultData>()
            .Produces<ActionResultData>(StatusCodes.Status400BadRequest)
            .Produces<ActionResultData>(StatusCodes.Status404NotFound);
        return app;
    }

    private static Task<IResult> ExecuteAction(
        int id,
        [Description("The id of the station at the other end of the line.")] int neighbourId,
        [Description("propose, accept, reject or revoke.")] string action,
        IBroker broker,
        BrokerLock brokerLock,
        IClock clock,
        DispatchEventService events,
        CancellationToken cancellationToken) =>
        brokerLock.RunAsync(async () =>
        {
            if (broker.GetDispatchers().FirstOrDefault(d => d.Id == id) is not { } dispatcher)
                return Results.NotFound(Failed($"Dispatcher with id {id} not found"));
            if (!Enum.TryParse<LineAgreementAction>(action, ignoreCase: true, out var agreementAction) || !Enum.IsDefined(agreementAction))
                return Results.BadRequest(Failed($"Invalid action: {action}"));

            var result = await broker.ExecuteAsync(agreementAction, dispatcher, neighbourId, broker.OperatingTimeFrom(clock.Reading.Time).Value, cancellationToken);
            if (result.Value is not { } agreement) return Results.BadRequest(Failed(result.Error));

            await events.PublishAsync(agreement, agreementAction, cancellationToken);
            return Results.Ok(new ActionResultData { Success = true });
        }, cancellationToken);

    private static ActionResultData Failed(string? error) => new() { Success = false, Error = error };
}
