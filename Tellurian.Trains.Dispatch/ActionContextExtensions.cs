using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch;

public static class ActionContextExtensions
{
    extension(ActionContext context)
    {
        /// <summary>
        /// The train's section before, whose arrival this action also marks; null when it marks none. Where a train
        /// controller lets the train go from a location they work (<see cref="TrainSectionKind.TrainController"/>, or
        /// the junction where the train comes off the controller's line), while the train is still marked on its way
        /// there, the driver phones once, passing or ready to leave: the go tells that the train has arrived.
        /// </summary>
        public TrainSection? ArrivesAlso
        {
            get
            {
                var section = context.Section;
                var isGo = context.Action == DispatchAction.Depart || context.Action == DispatchAction.Accept && section.IsAcceptTheGo;
                return isGo &&
                    section.Previous is { State: DispatchState.Departed } previous &&
                    (section.Kind == TrainSectionKind.TrainController || previous.Kind == TrainSectionKind.TrainController) &&
                    previous.IsOnLastTrackStretch &&
                    previous.ArrivingDispatcher?.Id == context.Dispatcher.Id
                        ? previous
                        : null;
            }
        }

        /// <summary>
        /// Executes the action represented by this context, updating the appropriate state.
        /// </summary>
        /// <returns>An Option indicating success or failure with error message.</returns>
        public Option<ActionContext> Execute()
        {
            return context.Action switch
            {
                // Dispatch actions - change TrainSection.State
                DispatchAction.Request => context.ExecuteRequest(onOtherTrack: false),
                DispatchAction.RequestOtherTrack => context.ExecuteRequest(onOtherTrack: true),
                // On a branch, accepting the driver's call is the go: the train is on its way; so too from a phone station.
                DispatchAction.Accept when context.Section.IsAcceptTheGo => context.ExecuteDepart(),
                DispatchAction.Accept => context.ExecuteDispatchAction(DispatchState.Accepted),
                DispatchAction.Reject => context.ExecuteDispatchAction(DispatchState.Rejected),
                DispatchAction.Revoke => context.ExecuteDispatchAction(DispatchState.Revoked),
                DispatchAction.Depart => context.ExecuteDepart(),
                DispatchAction.Pass => context.ExecutePass(),
                DispatchAction.Arrive => context.ExecuteDispatchAction(DispatchState.Arrived),
                DispatchAction.Clear => context.ExecuteDispatchAction(DispatchState.Canceled),

                // Train actions - change Train.State
                DispatchAction.AssignDriver => context.ExecuteTrainAction(TrainState.Manned),
                DispatchAction.Start => context.ExecuteTrainAction(TrainState.Running),
                DispatchAction.Cancel => context.ExecuteCancel(),
                DispatchAction.Abort => context.ExecuteTrainAction(TrainState.Aborted),
                DispatchAction.Complete => context.ExecuteTrainAction(TrainState.Completed),
                DispatchAction.UndoTrainState => context.ExecuteUndoTrainState(),

                _ => Option<ActionContext>.Fail($"Unknown action: {context.Action}")
            };
        }

        /// <summary>
        /// Executes the action and records the state change to the provided state providers.
        /// </summary>
        /// <param name="stateProvider">The composite state provider to record changes to.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>An Option indicating success or failure with error message.</returns>
        public async Task<Option<ActionContext>> ExecuteAndRecordAsync(
            ICompositeStateProvider? stateProvider,
            CancellationToken cancellationToken = default)
        {
            var arrivesAlso = context.ArrivesAlso;
            var result = context.Execute();

            if (!result.HasValue || stateProvider is null)
                return result;

            if (arrivesAlso is not null)
            {
                await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                    arrivesAlso.Id, DispatchState.Arrived, cancellationToken: cancellationToken).ConfigureAwait(false);
            }

            // Record the state change based on action type
            await context.RecordStateChangeAsync(stateProvider, cancellationToken).ConfigureAwait(false);

            return result;
        }

        private async Task RecordStateChangeAsync(ICompositeStateProvider stateProvider, CancellationToken cancellationToken)
        {
            var train = context.Section.Departure.Train;
            var section = context.Section;

            switch (context.Action)
            {
                // Dispatch actions - record to DispatchStateProvider
                case DispatchAction.Request or DispatchAction.RequestOtherTrack:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Requested, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Accept when section.State == DispatchState.Departed:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Departed, trackStretchIndex: section.CurrentTrackStretchIndex, cancellationToken: cancellationToken).ConfigureAwait(false);
                    if (train.State == TrainState.Running && train.PreviousState is (TrainState.Manned or TrainState.Planned))
                    {
                        await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                            train.Id, TrainState.Running, cancellationToken).ConfigureAwait(false);
                    }
                    break;
                case DispatchAction.Accept:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Accepted, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Reject:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Rejected, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Revoke:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Revoked, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Depart:
                    // On a branch outbound, the section is done when the train departs.
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, section.State, trackStretchIndex: section.CurrentTrackStretchIndex, cancellationToken: cancellationToken).ConfigureAwait(false);
                    // Also record implicit train state change to Running if it changed
                    if (train.State == TrainState.Running && train.PreviousState is (TrainState.Manned or TrainState.Planned))
                    {
                        await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                            train.Id, TrainState.Running, cancellationToken).ConfigureAwait(false);
                    }
                    break;

                case DispatchAction.Pass when context.PassTarget is not null:
                    await stateProvider.DispatchStateProvider.RecordPassAsync(
                        section.Id, context.PassTarget.Id, section.CurrentTrackStretchIndex, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Arrive:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Arrived, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Clear:
                    await stateProvider.DispatchStateProvider.RecordDispatchStateChangeAsync(
                        section.Id, DispatchState.Canceled, cancellationToken: cancellationToken).ConfigureAwait(false);
                    break;

                // Train actions - record to TrainStateProvider
                case DispatchAction.AssignDriver:
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, TrainState.Manned, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Start:
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, TrainState.Running, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Cancel:
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, TrainState.Canceled, cancellationToken).ConfigureAwait(false);
                    await RecordReturnTrainsAsync(stateProvider, train, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Abort:
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, TrainState.Aborted, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.Complete:
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, TrainState.Completed, cancellationToken).ConfigureAwait(false);
                    break;

                case DispatchAction.UndoTrainState:
                    // Record the resulting state after undo
                    await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                        train.Id, train.State, cancellationToken).ConfigureAwait(false);
                    await RecordReturnTrainsAsync(stateProvider, train, cancellationToken).ConfigureAwait(false);
                    break;
            }
        }

        // Canceling a train to a place without a dispatcher also cancels the planned return trains from there.
        private Option<ActionContext> ExecuteCancel()
        {
            var train = context.Section.Departure.Train;
            train.State = TrainState.Canceled;
            foreach (var returnTrain in train.ReturnTrains.TakeWhile(t => t.State == TrainState.Planned))
                returnTrain.State = TrainState.Canceled;
            return Option<ActionContext>.Success(context);
        }

        private Option<ActionContext> ExecuteRequest(bool onOtherTrack)
        {
            context.Section.IsOnOtherTrack = onOtherTrack;
            return context.ExecuteDispatchAction(DispatchState.Requested);
        }

        private Option<ActionContext> ExecuteDispatchAction(DispatchState newState)
        {
            context.Section.State = newState;
            if (newState is DispatchState.Rejected or DispatchState.Revoked) context.Section.IsOnOtherTrack = false;
            return Option<ActionContext>.Success(context);
        }

        private Option<ActionContext> ExecuteDepart()
        {
            if (context.ArrivesAlso is { } previous) previous.State = DispatchState.Arrived;

            // On a branch outbound, the section is done when the train departs.
            context.Section.State = context.Section.Kind == TrainSectionKind.OneDispatcherOutbound
                ? DispatchState.Arrived
                : DispatchState.Departed;
            context.Section.CurrentTrackStretchIndex = 0;
            context.Section.AdvancePastUncontrolledPlaces();

            // Implicitly set train to Running when departing manned, also when manned by its duty
            var train = context.Section.Departure.Train;
            if (train.EffectiveState == TrainState.Manned)
            {
                train.State = TrainState.Running;
            }

            return Option<ActionContext>.Success(context);
        }

        private Option<ActionContext> ExecutePass()
        {
            if (context.PassTarget is null)
                return Option<ActionContext>.Fail("Pass action requires a PassTarget");

            if (!context.Section.AdvanceToNextTrackStretch())
                return Option<ActionContext>.Fail("Cannot advance to next track stretch");

            return Option<ActionContext>.Success(context);
        }

        private Option<ActionContext> ExecuteTrainAction(TrainState newState)
        {
            context.Section.Departure.Train.State = newState;
            return Option<ActionContext>.Success(context);
        }

        private Option<ActionContext> ExecuteUndoTrainState()
        {
            var train = context.Section.Departure.Train;
            if (train.PreviousState is null)
                return Option<ActionContext>.Fail("No previous state to revert to");

            var wasCanceled = train.State == TrainState.Canceled;
            train.RevokeLastStateChange();
            // Undoing a cancel also brings back the return trains it canceled.
            if (wasCanceled)
            {
                foreach (var returnTrain in train.ReturnTrains.TakeWhile(t => t.State == TrainState.Canceled && t.PreviousState == TrainState.Planned))
                    returnTrain.RevokeLastStateChange();
            }
            return Option<ActionContext>.Success(context);
        }
    }

    private static async Task RecordReturnTrainsAsync(ICompositeStateProvider stateProvider, Train train, CancellationToken cancellationToken)
    {
        foreach (var returnTrain in train.ReturnTrains)
        {
            await stateProvider.TrainStateProvider.RecordTrainStateChangeAsync(
                returnTrain.Id, returnTrain.State, cancellationToken).ConfigureAwait(false);
        }
    }
}
