using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Dispatch.Utilities;
using LayoutTopology = Tellurian.Trains.Models.Timetables.LayoutTopology;

namespace Tellurian.Trains.Dispatch.Server.Mapping;

public static class DataMappingExtensions
{
    private const string ApiBase = "/api/v1";

    extension(StationDispatcher dispatcher)
    {
        public DispatcherSummaryData ToSummaryData() => new()
        {
            Id = dispatcher.Id,
            Signature = dispatcher.Signature,
            StationName = dispatcher.Name,
            Href = $"{ApiBase}/dispatchers/{dispatcher.Id}",
            Display = $"{ApiBase}/dispatchers/{dispatcher.Id}/display",
            IsDispatchedByPhone = dispatcher.Station.IsDispatchedByPhone,
            ByPhone = $"{ApiBase}/dispatchers/{dispatcher.Id}/by-phone"
        };

        // The dispatcher's lists at a moment of operation: every delayed train and at most maxAhead ahead. When the
        // moment cannot be decided, the problem is given instead: with an unknown clock time, the first maxAhead.
        // Each section also gets its neighbour, direction, delay, minutes late and order at the dispatcher's station.
        // With a topology, the tracks a train can't reach as they are drawn are marked.
        // The actions are named in the station's language, or the browser's when it has none.
        public DispatcherData ToData(ClockReading clock, Option<OperatingTime> now, int maxAhead, Panes per, IEnumerable<string> browserLanguages, LayoutTopology? topology = null)
        {
            var broker = dispatcher.Broker;
            var station = dispatcher.Station;
            var dayStart = broker.ScheduleStartTime;
            var problem = now.HasValue ? null : now.Errors.FirstOrDefault();
            var directions = new StationDirections(station, broker.TrainSections);
            Func<TrainSection, object?>? paneOf = per switch
            {
                Panes.Direction => section => directions.DirectionOf(section)?.Signature,
                Panes.Neighbour => section => section.NeighbourOf(station)?.Signature,
                _ => null,
            };
            var (arrivals, departures) = problem == OperatingTimeErrors.OperatingDayUnknown
                ? StationTrains.None
                : broker.GetCurrentTrainsFor(dispatcher, now.Value, maxAhead, paneOf);
            var atStation = broker.TrainSections.Where(s => s.NeighbourOf(station) is not null).ToList();
            IEnumerable<OperationPlace> panes = per switch
            {
                Panes.Direction => atStation.Select(directions.DirectionOf).OfType<OperationPlace>(),
                Panes.Neighbour => atStation.Select(s => s.NeighbourOf(station)).OfType<OperationPlace>(),
                _ => [],
            };
            var sequence = arrivals.Select(s => (Section: s, Time: s.ScheduledArrivalInPeriod(dayStart), IsArrival: true))
                .Concat(departures.Select(s => (Section: s, Time: s.ScheduledDepartureInPeriod(dayStart), IsArrival: false)))
                .OrderBy(x => x.Time)
                .ThenBy(x => x.IsArrival ? 0 : 1)
                .ThenBy(x => x.Section.Id)
                .Select((x, index) => (x.Section.Id, x.IsArrival, Sequence: index + 1))
                .ToDictionary(x => (x.Id, x.IsArrival), x => x.Sequence);

            return new DispatcherData
            {
                Id = dispatcher.Id,
                Signature = dispatcher.Signature,
                StationName = dispatcher.Name,
                PreferredLanguage = station.PreferredLanguage,
                Self = $"{ApiBase}/dispatchers/{dispatcher.Id}",
                Events = $"{ApiBase}/events?dispatcherId={dispatcher.Id}",
                IsDispatchedByPhone = station.IsDispatchedByPhone,
                Clock = clock.ToData(),
                Sides = [.. directions.SidesOf(panes).Select(side => new PaneSideData
                {
                    Side = side.Side.ToString(),
                    Panes = [.. side.Places.Select(p => p.ToData())],
                })],
                Problem = problem,
                LineAgreements = [.. broker.GetLineAgreementsFor(dispatcher).Select(agreement => agreement.ToData(browserLanguages))],
                Arrivals = [.. arrivals.Select(s => ToStationData(s, isArrival: true))],
                Departures = [.. departures.Select(s => ToStationData(s, isArrival: false))]
            };

            TrainSectionData ToStationData(TrainSection section, bool isArrival) =>
                section.ToData(ActionsInRow(section, isArrival), browserLanguages) with
                {
                    Neighbour = section.NeighbourOf(station)?.ToData(),
                    Direction = directions.DirectionOf(section)?.ToData(),
                    IsDelayed = now.Value is { } moment && (isArrival ? section.IsDelayedArrivalAt(moment, dayStart) : section.IsDelayedDepartureAt(moment, dayStart)),
                    DelayMinutes = WholeMinutesOf(isArrival ? section.ArrivalDelayAt(now.Value, dayStart) : section.DepartureDelayAt(now.Value, dayStart)),
                    Sequence = sequence[(section.Id, isArrival)],
                    IsWithoutRequest = broker.DepartsWithoutRequest(section) && section.State is DispatchState.None or DispatchState.Rejected or DispatchState.Revoked,
                    LineTakenBy = LineTakenBy(section, isArrival)?.Departure.Train.ToDisplayString(),
                    ArrivalTracks = section.ArrivalTrackDispatcher?.Id == dispatcher.Id ? TrackChoices(section, section.Arrival, section.Arrival.Track, isArrival: true) : [],
                    DepartureTracks = section.DepartureTrackDispatcher?.Id == dispatcher.Id ? TrackChoices(section, section.Departure, section.Departure.DepartureTrack, isArrival: false) : [],
                };

            IReadOnlyList<TrackChoiceData> TrackChoices(TrainSection section, TrainStationCall call, StationTrack current, bool isArrival) =>
                [.. call.At.Tracks
                    .OrderBy(track => track.DisplayOrder)
                    .Select(track => new TrackChoiceData(track.Number, $"{ApiBase}/train-sections/{section.Id}/tracks/{(isArrival ? "arrival" : "departure")}/{Uri.EscapeDataString(track.Number)}", track.Number == current.Number)
                    {
                        IsUnreachable = topology?.IsKnownUnreachable(section, isArrival, track.Number) == true,
                    })];

            // Told where the dispatcher would request the train, if the line were free.
            TrainSection? LineTakenBy(TrainSection section, bool isArrival) =>
                !isArrival && section.RequestingDispatcher?.Id == dispatcher.Id &&
                section.State is DispatchState.None or DispatchState.Rejected or DispatchState.Revoked &&
                section.Departure.Train.IsDispatchable && section.IsPreviousDeparted
                    ? section.LineTakenBy(broker.TrainSections)
                    : null;

            // Where the dispatcher has the section both among the departures and the arrivals, as a train controller
            // has between two locations they work, the arrival row has the actions of the train arriving, and the
            // departure row all others.
            IEnumerable<ActionContext> ActionsInRow(TrainSection section, bool isArrival)
            {
                var actions = broker.GetActionsFor(section, dispatcher);
                if (section.DepartureDispatcher?.Id != dispatcher.Id || section.ArrivalDispatcher?.Id != dispatcher.Id) return actions;
                return actions.Where(action => action.Action is DispatchAction.Arrive or DispatchAction.Pass == isArrival);
            }
        }
    }

    extension(LineAgreement agreement)
    {
        private LineAgreementData ToData(IEnumerable<string> browserLanguages)
        {
            var texts = Translations.For(agreement.Station.PreferredLanguage, browserLanguages);
            return new()
            {
                Neighbour = agreement.Neighbour.ToData(),
                State = agreement.State.ToString(),
                Actions = [.. agreement.Actions.Select(action =>
                {
                    var name = action.ToString().ToLowerInvariant();
                    return new ActionData(name, texts[$"Action_{name}"], $"{ApiBase}/dispatchers/{agreement.Station.Id}/lines/{agreement.Neighbour.Id}/without-request/{name}");
                })],
            };
        }
    }

    extension(ClockReading reading)
    {
        public ClockData ToData() => new()
        {
            OperatingDay = reading.Time?.Day.SessionNumber ?? 0,
            Weekday = reading.Time?.Day.Weekday?.ToString(),
            Time = reading.Time is { } time ? FormatTime(time.TimeOfDay) : null,
            State = reading.State.ToString(),
            IsRunning = reading.IsRunning,
        };
    }

    extension(TrainSection section)
    {
        public TrainSectionData ToData(IEnumerable<ActionContext> actions, IEnumerable<string> browserLanguages)
        {
            var train = section.Departure.Train;
            var data = new TrainSectionData
            {
                Id = section.Id,
                Train = train.ToDisplayString(),
                OperatingDay = train.OperatingDay,
                DriverDuty = train.DriverDuty,
                TrainOrigin = train.Origin?.ToData(),
                TrainDestination = train.Destination?.ToData(),
                Kind = section.Kind.ToString(),
                TrainState = train.EffectiveState.ToString(),
                State = section.State.ToString(),
                From = section.From.Signature,
                To = section.To.Signature,
                FromPlace = section.From.ToData(),
                ToPlace = section.To.ToData(),
                DepartedFrom = section.LastDepartedFrom?.ToData(),
                DepartureTrack = section.Departure.DepartureTrack.Number,
                ArrivalTrack = section.Arrival.Track.Number,
                ScheduledDeparture = FormatTime(section.Departure.Scheduled.DepartureTime),
                ScheduledArrival = FormatTime(section.Arrival.Scheduled.ArrivalTime),
                CurrentTrackStretch = section.CurrentTrackStretchIndex,
                TotalTrackStretches = section.TotalTrackStretches,
                IsByPhone = section.IsByPhone,
                OtherTrack = !section.HasOtherTrack ? null : section.IsOtherTrackLeft ? "Left" : "Right",
                IsOnOtherTrack = section.IsOnOtherTrack,
                IsGoByPhone = section.Kind == TrainSectionKind.TrainController || section.From.IsWorkedByTrainController,
                Actions = [],
            };
            return data with { Actions = [.. actions.Select(action => action.ToData(data, browserLanguages))] };
        }
    }

    extension(OperationPlace place)
    {
        public PlaceData ToData() => new(place.Signature, place.Name, place is Station { IsManned: true });
    }

    extension(ActionContext action)
    {
        // Named in the language of the dispatcher who does it.
        private ActionData ToData(TrainSectionData section, IEnumerable<string> browserLanguages)
        {
            var actionName = action.Action.ToString().ToLowerInvariant();
            var href = action.Action == DispatchAction.Pass && action.PassTarget is not null
                ? $"{ApiBase}/train-sections/{action.Section.Id}/actions/pass/{action.PassTargetIndex}"
                : $"{ApiBase}/train-sections/{action.Section.Id}/actions/{actionName}";

            var target = action.PassTarget?.Name;
            var texts = Translations.For((action.Dispatcher as StationDispatcher)?.Station.PreferredLanguage, browserLanguages);
            return new ActionData(actionName, texts.NameOf(actionName, target, section), href) { Target = target };
        }

        private int PassTargetIndex
        {
            get
            {
                if (action.PassTarget is null) return 0;
                var controlPoints = action.Section.IntermediateControlPoints.ToList();
                var index = controlPoints.FindIndex(cp => cp.Id == action.PassTarget.Id);
                return index >= 0 ? index : 0;
            }
        }
    }

    extension(Train train)
    {
        public string ToDisplayString() => $"{train.Company.Signature} {train.Identity.Prefix}{train.Identity.Number}";
    }

    private static string FormatTime(TimeSpan time) => $"{time.Hours:D2}:{time.Minutes:D2}";

    // A delay in whole minutes, negative when the train is early.
    public static int? WholeMinutesOf(TimeSpan? delay) => delay is { } late ? (int)late.TotalMinutes : null;
}
