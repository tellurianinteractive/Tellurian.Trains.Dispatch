using Tellurian.Trains.Dispatch.Register;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Display;

// A station's train register as the GUI shows it: the entries about the trains its dispatcher has a part in, and about
// itself and its neighbours set to be dispatched by phone, and its line agreements, the latest first, worded in the station's language.
public static class TrainRegisterDisplayExtensions
{
    private const string BetweenSeparator = " – ";

    extension(StationDispatcher dispatcher)
    {
        public TrainRegisterDisplayData ToRegisterDisplayData(ClockReading clock, Translations texts)
        {
            var broker = dispatcher.Broker;
            var station = dispatcher.Station;
            var sections = broker.TrainSections.ToDictionary(s => s.Id);
            var stations = broker.GetDispatchers().OfType<StationDispatcher>().ToDictionary(d => d.Id, d => d.Station);
            var neighbours = broker.TrainSections.Select(s => s.NeighbourOf(station)).OfType<Station>().Select(s => s.Id).ToHashSet();
            var hasSeveralDays = broker.TrainSections.Any(s => s.Departure.Train.OperatingDay > 1);
            return new()
            {
                Id = dispatcher.Id,
                Signature = dispatcher.Signature,
                StationName = dispatcher.Name,
                PreferredLanguage = station.PreferredLanguage,
                Events = $"/api/v1/events?dispatcherId={dispatcher.Id}",
                Clock = clock.ToData().ToDisplayData(texts),
                Rows = [.. broker.Register.Reverse().Select(entry => entry switch
                {
                    TrainActionEntry done => sections.TryGetValue(done.SectionId, out var section) && IsAbout(section, done)
                        ? RowOf(done, section)
                        : null,
                    DispatchedByPhoneEntry byPhone => (byPhone.StationId == station.Id || neighbours.Contains(byPhone.StationId)) && stations.TryGetValue(byPhone.StationId, out var other)
                        ? StationRowOf(byPhone, other)
                        : null,
                    TrackChangedEntry changed => changed.DispatcherId == dispatcher.Id && sections.TryGetValue(changed.SectionId, out var section)
                        ? TrackRowOf(changed, section)
                        : null,
                    LineAgreementEntry agreement => dispatcher.Id == agreement.DispatcherId || dispatcher.Id == agreement.NeighbourId
                        ? AgreementRowOf(agreement)
                        : null,
                }).OfType<TrainRegisterRowData>()],
            };

            bool IsAbout(TrainSection section, TrainActionEntry done) =>
                done.DispatcherId == dispatcher.Id ||
                section.Dispatchers.Any(d => d.Id == dispatcher.Id) ||
                section.Places.OfType<Layout.SignalControlledPlace>().Any(p => p.Id == done.PassedPlaceId && p.ControlledBy?.Id == dispatcher.Id);

            TrainRegisterRowData RowOf(TrainActionEntry done, TrainSection section) => new()
            {
                Sequence = done.Sequence,
                Time = TimeOf(done.At),
                Train = section.Departure.Train.ToDisplayString(),
                Action = done.Action == DispatchAction.Pass
                    ? texts.Format("Register_pass", section.Places.FirstOrDefault(p => p.Id == done.PassedPlaceId)?.Name)
                    : texts[$"Register_{done.Action.ToString().ToLowerInvariant()}"],
                Between = $"{section.From.Name}{BetweenSeparator}{section.To.Name}",
                By = stations.TryGetValue(done.DispatcherId, out var by) ? by.Name : null,
                Punctuality = texts.Punctuality(DataMappingExtensions.WholeMinutesOf(DelayOf(done, section))),
            };

            TrainRegisterRowData TrackRowOf(TrackChangedEntry changed, TrainSection section) => new()
            {
                Sequence = changed.Sequence,
                Time = TimeOf(changed.At),
                Train = section.Departure.Train.ToDisplayString(),
                Action = texts.Format("Register_trackchanged", changed.Track),
                Between = (changed.IsAtDeparture ? section.From : section.To).Name,
                By = dispatcher.Name,
            };

            TrainRegisterRowData StationRowOf(DispatchedByPhoneEntry byPhone, Station other) => new()
            {
                Sequence = byPhone.Sequence,
                Time = TimeOf(byPhone.At),
                Action = texts.Format(byPhone.IsDispatchedByPhone ? "Register_byphone" : "Register_bytablet", other.Name),
            };

            TrainRegisterRowData AgreementRowOf(LineAgreementEntry agreement) => new()
            {
                Sequence = agreement.Sequence,
                Time = TimeOf(agreement.At),
                Action = texts[$"Register_withoutrequest_{agreement.Action.ToString().ToLowerInvariant()}"],
                Between = $"{NameOf(agreement.DispatcherId)}{BetweenSeparator}{NameOf(agreement.NeighbourId)}",
                By = NameOf(agreement.DispatcherId),
            };

            string? NameOf(int stationId) => stations.GetValueOrDefault(stationId)?.Name;

            // How late the train departed or arrived, as it was marked.
            TimeSpan? DelayOf(TrainActionEntry done, TrainSection section) => done.At?.InPeriod(broker.ScheduleStartTime) is { } moment
                ? done.Action switch
                {
                    DispatchAction.Depart => moment - section.ScheduledDepartureInPeriod(broker.ScheduleStartTime),
                    DispatchAction.Arrive => moment - section.ScheduledArrivalInPeriod(broker.ScheduleStartTime),
                    _ => null,
                }
                : null;

            string? TimeOf(OperatingTime? at) => at is null ? null
                : hasSeveralDays && at.ToClockTime(broker.ScheduleStartTime).Day.SessionNumber is { } day ? $"{texts.Format("Day", day)}: {at.TimeOfDay:hh\\:mm}"
                : $"{at.TimeOfDay:hh\\:mm}";
        }
    }
}
