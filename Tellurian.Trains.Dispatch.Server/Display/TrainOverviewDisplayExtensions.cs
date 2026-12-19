using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Where every active train is, as the GUI shows it: on a map of the timetable stretches chosen, and in a list.
public static class TrainOverviewDisplayExtensions
{
    private const string WaySeparator = " → ";

    extension(IBroker broker)
    {
        // stretches: the ids of the timetable stretches to show ("1,5"), or null for the whole layout.
        public TrainOverviewDisplayData ToOverviewDisplayData(
            ClockReading clock, LayoutMap? map, string? stretches, TrainOverviewSettings settings, Translations texts)
        {
            var shown = map is null ? null : new ShownStretches(map, stretches);
            var positions = broker
                .TrainPositionsAt(broker.OperatingTimeFrom(clock.Time).Value, TimeSpan.FromMinutes(settings.MinutesShownAfterArrival))
                .Where(position => shown is null || shown.Includes(position))
                .OrderBy(position => position.Train.Identity.Number)
                .ThenBy(position => position.Train.Id)
                .ToList();
            var hasSeveralDays = positions.DistinctBy(position => position.Train.OperatingDay).Count() > 1;
            var trains = positions.Select(position => (Position: position, Row: RowOf(position))).ToList();
            return new()
            {
                Events = "/api/v1/events",
                Clock = clock.ToData().ToDisplayData(texts),
                Stretches = map is { Stretches.Count: > 0 } && shown is not null
                    ? [new(null, texts["WholeLayout"], null, shown.IsWholeLayout), .. map.Stretches.Select(s => ChoiceOf(s, shown))]
                    : [],
                Map = map is not null && shown is not null ? new TrainMapLayout(shown, map.FontSize).ToData(trains) : null,
                Rows = [.. trains.Select(train => train.Row)],
            };

            static StretchChoiceData ChoiceOf(LayoutMapStretch stretch, ShownStretches shown) =>
                new(shown.ValueWhenToggled(stretch), $"{stretch.Number} {stretch.Description}".Trim(), stretch.Color, shown.IsSelected(stretch));

            TrainOverviewRowData RowOf(TrainPosition position)
            {
                var minutesLate = DataMappingExtensions.WholeMinutesLate(position.Delay);
                return new()
                {
                    Key = position.Train.Id,
                    Train = position.Train.ToDisplayString(),
                    Where = position switch
                    {
                        TrainAtPlace at => at.Place.Name,
                        TrainBetweenPlaces between => $"{between.From.Name}{WaySeparator}{between.To.Name}",
                    },
                    IsOnLine = position is TrainBetweenPlaces,
                    Destination = position.Destination.Name,
                    IsDelayed = minutesLate is not null,
                    Notes = [.. NotesOf(position.Train, minutesLate)],
                };
            }

            IEnumerable<string> NotesOf(Train train, int? minutesLate)
            {
                if (minutesLate is { } minutes) yield return texts.Format("MinutesLate", minutes);
                if (train.IsCanceledOrAborted) yield return texts["Register_cancel"];
                if (hasSeveralDays) yield return texts.Format("Day", train.OperatingDay);
            }
        }
    }
}
