using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Services;

// Tells the dispatchers concerned that an action has been done, whoever did it: a dispatcher, or the simulator.
public static class DispatchEventPublishing
{
    extension(DispatchEventService eventService)
    {
        public ValueTask PublishAsync(LineAgreement agreement, LineAgreementAction action, CancellationToken cancellationToken = default) =>
            eventService.PublishAsync(new LineAgreementChangedEvent
            {
                EventType = DispatchEventTypes.LineAgreementChanged,
                Timestamp = DateTimeOffset.UtcNow,
                TrainSectionId = 0,
                Train = string.Empty,
                Action = action.ToString(),
                AffectedDispatcherIds = [agreement.Station.Id, agreement.Neighbour.Id],
                DispatcherId = agreement.Station.Id,
                NeighbourId = agreement.Neighbour.Id,
                IsAgreed = agreement.State == LineAgreementState.Agreed,
            }, cancellationToken);

        public ValueTask PublishAsync(ActionContext action, CancellationToken cancellationToken = default)
        {
            var section = action.Section;
            var train = section.Departure.Train;
            var affectedDispatcherIds = section.Dispatchers.Select(d => d.Id).ToList();

            if (action is { Action: DispatchAction.Pass, PassTarget: { } passTarget })
            {
                if (passTarget.ControlledByDispatcherId > 0) affectedDispatcherIds.Add(passTarget.ControlledByDispatcherId);
                return eventService.PublishAsync(new ControlPointPassedEvent
                {
                    EventType = DispatchEventTypes.ControlPointPassed,
                    Timestamp = DateTimeOffset.UtcNow,
                    TrainSectionId = section.Id,
                    Train = train.ToDisplayString(),
                    Action = action.Action.ToString(),
                    AffectedDispatcherIds = affectedDispatcherIds.Distinct().ToList(),
                    ControlPointName = passTarget.Name,
                    NewTrackStretchIndex = section.CurrentTrackStretchIndex
                }, cancellationToken);
            }

            DispatchEvent evt = action.IsTrainAction
                ? new TrainStateChangedEvent
                {
                    EventType = DispatchEventTypes.TrainStateChanged,
                    Timestamp = DateTimeOffset.UtcNow,
                    TrainSectionId = section.Id,
                    Train = train.ToDisplayString(),
                    Action = action.Action.ToString(),
                    AffectedDispatcherIds = affectedDispatcherIds,
                    PreviousState = train.PreviousState?.ToString() ?? "Unknown",
                    NewState = train.State.ToString()
                }
                : new DispatchStateChangedEvent
                {
                    EventType = DispatchEventTypes.DispatchStateChanged,
                    Timestamp = DateTimeOffset.UtcNow,
                    TrainSectionId = section.Id,
                    Train = train.ToDisplayString(),
                    Action = action.Action.ToString(),
                    AffectedDispatcherIds = affectedDispatcherIds,
                    PreviousState = "Unknown", // Would need to track previous state
                    NewState = section.State.ToString()
                };
            return eventService.PublishAsync(evt, cancellationToken);
        }
    }
}
