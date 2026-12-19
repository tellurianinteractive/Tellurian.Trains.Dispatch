using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Diagrams;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

// Where every active train is, as the GUI shows it: on a diagram of the timetable stretches chosen.
internal static class TrainOverviewDisplayExtensions
{
    extension(IBroker broker)
    {
        public TrainDiagram ToTrainDiagram(ClockReading clock, ShownStretches shown, TrainOverviewSettings settings)
        {
            var now = broker.OperatingTimeFrom(clock.Time).Value;
            var activeAfterArrival = TimeSpan.FromMinutes(settings.MinutesShownAfterArrival);
            var positions = broker.TrainPositionsAt(now, activeAfterArrival).OrderBy(position => position.Train.Identity.Number).ThenBy(position => position.Train.Id);
            var (content, trains, minutesLate) = shown.Topology.ContentOf(positions, broker.TrackUsesAt(now, activeAfterArrival));
            return new(
                DispatchDiagramStyles.Ebicos900PartOf(shown.WholeTopology).Draw(shown.Topology, content),
                DispatchDiagramStyles.TrainAreasOf(shown.Topology, content, shown.WholeTopology),
                trains,
                minutesLate);
        }
    }

    extension(ClockReading clock)
    {
        // map and diagram: null when the layout has no track to show.
        public TrainOverviewDisplayData ToOverviewDisplayData(LayoutMap? map, ShownStretches? shown, TrainDiagramData? diagram, Translations texts) => new()
        {
            Events = "/api/v1/events",
            Clock = clock.ToData().ToDisplayData(texts),
            Stretches = map is { Stretches.Count: > 0 } && shown is not null
                ? [new(null, texts["WholeLayout"], null, shown.IsWholeLayout), .. map.Stretches.Select(stretch => ChoiceOf(stretch, shown))]
                : [],
            Diagram = diagram,
        };
    }

    private static StretchChoiceData ChoiceOf(LayoutMapStretch stretch, ShownStretches shown) =>
        new(shown.ValueWhenToggled(stretch), $"{stretch.Number} {stretch.Description}".Trim(), stretch.Color, shown.IsSelected(stretch));
}
