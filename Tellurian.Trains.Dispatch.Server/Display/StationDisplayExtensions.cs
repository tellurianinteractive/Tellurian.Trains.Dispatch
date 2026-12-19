using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

// A station's page as the GUI shows it, made from the dispatcher's data: the lists of the view, each train with its
// texts in the station's language and its buttons. The GUI shows it as given, with icons and styling of its own.
public static class StationDisplayExtensions
{
    public const string Flipped = "flipped";
    private const string Unflipped = "";
    private const string OperatingDayUnknown = "OperatingDayUnknown";
    private const string Departed = "Departed";
    private const string LeftTrack = "Left";
    private const string TrainController = "TrainController";
    private const string SidesSeparator = " – ";
    private const string PanesSeparator = "/";

    extension(DispatcherData dispatcher)
    {
        public StationDisplayData ToDisplayData(StationView view, bool flipped, Translations texts) => new()
        {
            Id = dispatcher.Id,
            Signature = dispatcher.Signature,
            StationName = dispatcher.StationName,
            PreferredLanguage = dispatcher.PreferredLanguage,
            Events = dispatcher.Events,
            Register = $"{dispatcher.Self}/register",
            Clock = dispatcher.Clock.ToDisplayData(texts),
            Problem = dispatcher.Problem is { } problem ? new MessageData(texts[problem], problem == OperatingDayUnknown ? "error" : "notice") : null,
            Notice = dispatcher.IsDispatchedByPhone ? new MessageData(texts["DispatchedByPhone"], "notice") : null,
            PaneOrders = view != StationView.All && dispatcher.Sides.Sum(s => s.Panes.Count) > 1
                ? [new ChoiceData(Unflipped, dispatcher.PaneOrderText(flipped: false), !flipped), new ChoiceData(Flipped, dispatcher.PaneOrderText(flipped: true), flipped)]
                : [],
            Lists = [.. dispatcher.ListsFor(view, flipped).Select(list => list.ToDisplayData(view, texts))],
        };

        // The station's arrivals and departures, in the order of their time at the station.
        public IReadOnlyList<TrainListItem> Items =>
            [.. dispatcher.Arrivals.Select(s => new TrainListItem(s, IsArrival: true, dispatcher.Signature))
                .Concat(dispatcher.Departures.Select(s => new TrainListItem(s, IsArrival: false, dispatcher.Signature)))
                .OrderBy(i => i.Sequence)];

        // The lists to show in a view, each with its trains in the order of their time at the station. Lists per direction
        // or neighbour are in the order of the station's panes from left to right, flipped when asked; lists without
        // a pane there come last, by name.
        public IReadOnlyList<TrainList> ListsFor(StationView view, bool flipped = false) => view switch
        {
            StationView.All => [new TrainList(null, NeighboursOf(dispatcher.Items), dispatcher.Items)],
            StationView.ByDirection => InPaneOrder(GroupBy(dispatcher.Items, i => i.Section.Direction), dispatcher.PanesInOrder(flipped)),
            StationView.ByNeighbour => InPaneOrder(GroupBy(dispatcher.Items, i => i.Section.Neighbour), dispatcher.PanesInOrder(flipped)),
            _ => throw new ArgumentOutOfRangeException(nameof(view), view, null),
        };

        // The panes in order, from left to right.
        public IReadOnlyList<PlaceData> PanesInOrder(bool flipped)
        {
            var panes = dispatcher.Sides.SelectMany(side => side.Panes).ToList();
            if (flipped) panes.Reverse();
            return panes;
        }

        // The order as a viewer reads it: the sides separated by a dash and the panes on a side by a slash,
        // e.g. "Nättelund – Sura by/Rise".
        public string PaneOrderText(bool flipped)
        {
            var sides = dispatcher.Sides.Select(side => flipped ? side.Panes.Reverse() : side.Panes);
            if (flipped) sides = sides.Reverse();
            return string.Join(SidesSeparator, sides.Select(panes => string.Join(PanesSeparator, panes.Select(p => p.Name))));
        }
    }

    extension(ClockData clock)
    {
        public ClockDisplayData? ToDisplayData(Translations texts) => clock.Time is { } time
            ? new()
            {
                Day = clock.OperatingDay > 0 ? texts.Format("Day", clock.OperatingDay)
                    : Enum.TryParse<DayOfWeek>(clock.Weekday, out var weekday) ? texts[$"Weekday_{weekday}"] : null,
                Time = time,
                State = texts[$"ClockState_{clock.State}"],
                IsRunning = clock.IsRunning,
            }
            : null;
    }

    extension(TrainList list)
    {
        private TrainListDisplayData ToDisplayData(StationView view, Translations texts) => new()
        {
            Heading = view switch
            {
                StationView.ByDirection => list.Place is null ? null : texts.Format("Towards", list.Place.Name),
                StationView.ByNeighbour => list.Place?.Name,
                _ => null,
            },
            // For a direction, the neighbours it leads to, when they are other than the place next to the station.
            SubHeading = view == StationView.ByDirection && list.Neighbours.Any(n => n.Signature != list.Place?.Signature)
                ? string.Join(", ", list.Neighbours.Select(n => n.Name))
                : null,
            Rows = [.. list.Items.Select(item => item.ToRowData(texts))],
        };
    }

    extension(TrainListItem item)
    {
        public TrainRowData ToRowData(Translations texts)
        {
            var section = item.Section;
            return new()
            {
                Key = $"{section.Id}-{(item.IsArrival ? "a" : "d")}",
                IsArrival = item.IsArrival,
                IsDelayed = section.IsDelayed == true || section.DelayMinutes is not null,
                DispatchState = section.State,
                TrainState = section.TrainState,
                ArrivalOrDeparture = item.IsArrival ? texts["Arrival"] : texts["Departure"],
                Time = item.Time,
                TimeNotes = section.DelayMinutes is { } minutes ? [texts.Format("MinutesLate", minutes)]
                    : section.IsDelayed == true ? [texts["Delayed"]]
                    : [],
                Train = section.Train,
                TrainNotes = section.OperatingDay > 1 ? [texts.Format("Day", section.OperatingDay)] : [],
                OtherEnd = item.Terminus is { } terminus ? texts.Format(item.IsArrival ? "FromPlace" : "ToPlace", terminus.Name) : null,
                OtherEndNotes = [.. item.OtherEndNotes(texts)],
                Track = item.Track,
                State = item.IsNotManned ? texts["NotManned"] : texts[$"DispatchState_{section.State}"],
                StateNotes = [.. item.StateNotes(texts)],
                Buttons = [.. section.Actions.Select(action => new ButtonData
                {
                    Text = action.Name switch
                    {
                        ActionNames.Pass => texts.Format("Action_pass", action.Target),
                        ActionNames.AssignDriver when section.DriverDuty is { } duty => texts.Format("MannedByDuty", duty),
                        // A train controller lets the train go by phone: accepting is the go between two locations
                        // they work, and so is marking the train as departed from one of them.
                        ActionNames.Accept when section.Kind == TrainController => texts["Action_go"],
                        ActionNames.Depart when section.IsGoByPhone => texts["Action_go"],
                        ActionNames.RequestOtherTrack => texts[section.OtherTrack == LeftTrack ? "Action_requestlefttrack" : "Action_requestrighttrack"],
                        _ => texts[$"Action_{action.Name}"],
                    },
                    Label = action.Name == ActionNames.AssignDriver ? section.DriverDuty : null,
                    Action = action,
                })],
            };
        }

        private IEnumerable<string> OtherEndNotes(Translations texts)
        {
            if (item.Via is { } via) yield return texts.Format("Via", via.Name);
            if (item.Elsewhere is { } elsewhere) yield return texts.Format(item.IsArrival ? "ToPlace" : "FromPlace", elsewhere.Name);
            if (item.ClearedWith is { } clearedWith) yield return texts.Format("ClearedWith", clearedWith.Name);
            else if (item.Section.Kind == TrainController) yield return texts["DriverPhones"];
            else if (item.IsClearedInternally) yield return texts["ClearedInternally"];
            if (item.Section.IsByPhone) yield return texts["ByPhone"];
        }

        private IEnumerable<string> StateNotes(Translations texts)
        {
            var section = item.Section;
            if (item.IsNotManned) yield break;
            yield return section.DepartedFrom is { } departedFrom
                ? texts.Format("DepartedFrom", departedFrom.Name)
                : texts[$"TrainState_{section.TrainState}"];
            if (section.IsOnOtherTrack) yield return texts[section.OtherTrack == LeftTrack ? "OnLeftTrack" : "OnRightTrack"];
            if (section.LineTakenBy is { } other) yield return texts.Format("LineTakenBy", other);
            if (section.State == Departed && section.TotalTrackStretches > 1)
                yield return texts.Format("Block", section.CurrentTrackStretch + 1, section.TotalTrackStretches);
        }
    }

    private static List<TrainList> GroupBy(IEnumerable<TrainListItem> items, Func<TrainListItem, PlaceData?> placeOf) =>
        [.. items
            .GroupBy(i => placeOf(i)?.Signature)
            .Select(g => new TrainList(placeOf(g.First()), NeighboursOf(g), [.. g]))
            .OrderBy(l => l.Place is null)
            .ThenBy(l => l.Place?.Name, StringComparer.CurrentCulture)];

    private static List<TrainList> InPaneOrder(List<TrainList> lists, IReadOnlyList<PlaceData> panes)
    {
        var positions = panes.Select((pane, index) => (pane.Signature, index)).DistinctBy(p => p.Signature).ToDictionary(p => p.Signature, p => p.index);
        return [.. lists.OrderBy(list => list.Place is { } place && positions.TryGetValue(place.Signature, out var position) ? position : int.MaxValue)];
    }

    private static List<PlaceData> NeighboursOf(IEnumerable<TrainListItem> items) =>
        [.. items
            .Select(i => i.Section.Neighbour)
            .OfType<PlaceData>()
            .DistinctBy(p => p.Signature)
            .OrderBy(p => p.Name, StringComparer.CurrentCulture)];
}
