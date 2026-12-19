using Microsoft.Extensions.DependencyInjection;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// Dispatching through the API, with the time pushed by the test through the injected ITime.
[TestClass]
public sealed class DispatchingTests
{
    private static readonly ClockTime Day2At0800 = ClockTime.InSession(2, TimeSpan.FromHours(8));
    private static readonly ClockTime Day2At0500 = ClockTime.InSession(2, TimeSpan.FromHours(5));

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task BeforeAnyTime_IsPushed_TheFirstTrainsAreShown()
    {
        await using var server = new DispatchServer();

        var spiten = await DispatcherAsync(server, "Spn");

        Assert.AreEqual("ClockTimeUnknown", spiten.Problem);
        Assert.IsNull(spiten.Clock.Time);
        Assert.HasCount(10, spiten.Arrivals.Concat(spiten.Departures), "Arrivals and departures together.");
    }

    [TestMethod]
    public async Task APushedTime_DecidesTheDelayedTrainsAndTheTenAhead()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0800);
        server.Time.StateChanged(ClockState.Running);

        var spiten = await DispatcherAsync(server, "Spn");

        Assert.IsNull(spiten.Problem);
        Assert.AreEqual(new ClockData { OperatingDay = 2, Time = "08:00", State = "Running", IsRunning = true }, spiten.Clock);
        var trains = spiten.Arrivals.Concat(spiten.Departures).ToList();
        Assert.IsPositive(trains.Count(t => t.IsDelayed == true), "The trains before 08:00 are not dispatched, so they are delayed.");
        Assert.HasCount(10, trains.Where(t => t.IsDelayed == false), "Ten trains ahead, arrivals and departures together.");
    }

    [TestMethod]
    public async Task TheTrainsAhead_AreAsManyAsAsked()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0800);
        var spiten = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Spn");

        var twenty = await server.GetDispatcherAsync($"{spiten.Href}?max=20", Cancellation);
        var all = await server.GetDispatcherAsync($"{spiten.Href}?max=all", Cancellation);
        var perDirection = await server.GetDispatcherAsync($"{spiten.Href}?max=10&per=direction", Cancellation);

        Assert.HasCount(20, Ahead(twenty));
        Assert.IsGreaterThan(20, Ahead(all).Count, "All trains ahead are more than twenty.");
        var byDirection = Ahead(perDirection).GroupBy(t => t.Direction?.Signature).ToList();
        Assert.IsTrue(byDirection.All(d => d.Count() <= 10), "Each direction has at most ten ahead.");
        Assert.Contains(d => d.Count() == 10, byDirection);
        using var invalidMax = await server.CreateClient().GetAsync($"{spiten.Href}?max=many", Cancellation);
        using var invalidPer = await server.CreateClient().GetAsync($"{spiten.Href}?per=train", Cancellation);
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, invalidMax.StatusCode);
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, invalidPer.StatusCode);

        static List<TrainSectionData> Ahead(DispatcherData data) => [.. data.Arrivals.Concat(data.Departures).Where(t => t.IsDelayed == false)];
    }

    // Gårdsjö is in Sweden, Spiten in Norway.
    [TestMethod]
    public async Task Actions_AreNamedInTheStationsLanguage_AsOnItsPage()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0800);
        var gardsjo = await ActionsAsync("Gdö");
        var spiten = await ActionsAsync("Spn");

        Assert.Contains(action => action.Name == "cancel" && action.DisplayName == "Ställ in tåget", gardsjo);
        Assert.DoesNotContain(action => action.DisplayName == "Ställ in tåget", spiten);

        var result = await server.ExecuteAsync(gardsjo.First(action => action.Name == "cancel"), Cancellation);
        Assert.IsTrue(result.Success, result.Error);
        Assert.Contains(action => action is { Name: "undotrainstate", DisplayName: "Ångra" }, result.TrainSection!.Actions, "Also in the answer to an action.");

        async Task<List<ActionData>> ActionsAsync(string signature)
        {
            var href = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == signature).Href;
            var data = await server.GetDispatcherAsync($"{href}?max=all", Cancellation);
            var page = await server.GetStationDisplayAsync($"{href}/display?max=all", Cancellation);
            var actions = data.Arrivals.Concat(data.Departures).SelectMany(section => section.Actions).ToList();
            var buttons = page.Lists.SelectMany(list => list.Rows).SelectMany(row => row.Buttons).ToList();
            Assert.IsNotEmpty(actions);
            Assert.IsTrue(buttons.All(button => button.Text == button.Action.DisplayName), "The data says what the page says.");
            return actions;
        }
    }

    // A train arriving at Gårdsjö and going on from there.
    [TestMethod]
    public async Task AChangedArrivalTrack_ChangesTheDeparture_UntilThatIsChangedOnItsOwn()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0800);
        var (arrival, departure) = await TrainAsync(null);
        var others = arrival.ArrivalTracks.Where(track => !track.IsSelected).ToList();
        Assert.IsGreaterThan(1, others.Count);
        Assert.AreEqual(arrival.ArrivalTrack, arrival.ArrivalTracks.Single(track => track.IsSelected).Track);

        Assert.IsTrue((await ChangeAsync(others[0])).Success);
        (arrival, departure) = await TrainAsync(arrival.Id);
        Assert.AreEqual((others[0].Track, others[0].Track), (arrival.ArrivalTrack, departure.DepartureTrack));

        Assert.IsTrue((await ChangeAsync(departure.DepartureTracks.Single(track => track.Track == others[1].Track))).Success);
        Assert.IsTrue((await ChangeAsync(arrival.ArrivalTracks.Single(track => !others.Contains(track) && track.Track != others[0].Track && track.Track != others[1].Track))).Success);
        (arrival, departure) = await TrainAsync(arrival.Id);
        Assert.AreNotEqual(others[0].Track, arrival.ArrivalTrack);
        Assert.AreEqual(others[1].Track, departure.DepartureTrack, "Changed on its own, it stays.");

        var noTrack = await ChangeAsync(others[0] with { Href = $"{others[0].Href}x" });
        Assert.IsFalse(noTrack.Success);
        var page = await server.GetStationDisplayAsync((await StationAsync()).Display + "?max=all", Cancellation);
        var row = page.Lists.SelectMany(list => list.Rows).Single(row => row.Key == $"{departure.Id}-d");
        Assert.AreEqual(others[1].Track, row.Track);
        Assert.AreEqual(row.Track, row.Tracks.Single(track => track.IsSelected).Track);

        async Task<DispatcherSummaryData> StationAsync() => (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Gdö");

        async Task<(TrainSectionData Arrival, TrainSectionData Departure)> TrainAsync(int? arrivalId)
        {
            var data = await server.GetDispatcherAsync($"{(await StationAsync()).Href}?max=all", Cancellation);
            var arrival = data.Arrivals.First(a => (arrivalId is null || a.Id == arrivalId) && a.OperatingDay == 2 && a.ArrivalTracks.Count > 3 && data.Departures.Any(d => IsSameTrain(a, d)));
            return (arrival, data.Departures.First(d => IsSameTrain(arrival, d)));
        }

        static bool IsSameTrain(TrainSectionData one, TrainSectionData other) => one.Train == other.Train && one.OperatingDay == other.OperatingDay;

        Task<ActionResultData> ChangeAsync(TrackChoiceData track) => server.ExecuteAsync(new ActionData("", "", track.Href), Cancellation);
    }

    [TestMethod]
    public async Task AStationDispatchedByPhone_HasItsPartDoneByTheOtherEnd()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var rise = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Rse");
        var spitenHref = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Spn").Href;

        using var set = await server.CreateClient().PostAsync(rise.ByPhone, content: null, Cancellation);
        set.EnsureSuccessStatusCode();

        Assert.IsTrue((await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Rse").IsDispatchedByPhone);
        var spiten = await server.GetDispatcherAsync($"{spitenHref}?max=all", Cancellation);
        var withRise = spiten.Arrivals.Concat(spiten.Departures).Where(s => s.Neighbour?.Signature == "Rse").ToList();
        Assert.IsNotEmpty(withRise);
        Assert.IsTrue(withRise.All(s => s.IsByPhone));
        Assert.IsFalse(withRise.SelectMany(s => s.Actions).Any(a => a.Name == "request"), "Nothing is requested from a phone station.");
        var page = await server.GetStationDisplayAsync($"{rise.Href}/display", Cancellation);
        Assert.IsNotNull(page.Notice, "The phone station's own page tells that it is dispatched by phone.");
        Assert.IsNotEmpty(page.Lists.SelectMany(l => l.Rows));
        Assert.IsEmpty(page.Lists.SelectMany(l => l.Rows).SelectMany(r => r.Buttons), "The phone station has nothing to do in the app.");

        using var cleared = await server.CreateClient().DeleteAsync(rise.ByPhone, Cancellation);
        cleared.EnsureSuccessStatusCode();
        Assert.IsFalse((await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Rse").IsDispatchedByPhone);
        using var unknown = await server.CreateClient().PostAsync("/api/v1/dispatchers/-1/by-phone", content: null, Cancellation);
        Assert.AreEqual(System.Net.HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [TestMethod]
    public async Task ATrainEndingAlongTheLine_ShowsWhereItRunsAndWhoItIsClearedWith()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var dispatchers = await server.GetDispatchersAsync(Cancellation);
        var rise = await server.GetDispatcherAsync($"{dispatchers.Single(d => d.Signature == "Rse").Href}?max=all", Cancellation);
        var spiten = await server.GetDispatcherAsync($"{dispatchers.Single(d => d.Signature == "Spn").Href}?max=all", Cancellation);

        // Kp 5624 runs from Rise to Tremetsrud, along the line to Spiten, and is cleared between Rise and Spiten.
        var atRise = rise.Departures.First(s => s.Train.EndsWith("5624", StringComparison.Ordinal));
        var atSpiten = spiten.Arrivals.First(s => s.Train.EndsWith("5624", StringComparison.Ordinal));

        Assert.AreEqual(new PlaceData("Tre", "Tremetsrud", false), atRise.ToPlace);
        Assert.AreEqual("Spn", atRise.Neighbour!.Signature);
        Assert.AreEqual(new PlaceData("Rse", "Rise", true), atSpiten.FromPlace);
        Assert.AreEqual("Tre", atSpiten.ToPlace!.Signature, "At Spiten, the train is shown to end at Tremetsrud.");
        Assert.AreEqual("Rse", atSpiten.Neighbour!.Signature);
    }

    [TestMethod]
    public async Task ATrainToMan_ShowsItsDriverDuty()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var mohult = await DispatcherAsync(server, "Mot");

        var re2512 = mohult.Departures.First(s => s.Train.EndsWith("2512", StringComparison.Ordinal));

        Assert.Contains(a => a.Name == "assigndriver", re2512.Actions);
        Assert.IsFalse(string.IsNullOrWhiteSpace(re2512.DriverDuty), "The driver duty to call when the driver is missing.");
    }

    [TestMethod]
    public async Task ATrainFromWhereNoDispatcherChecksIt_IsMannedWithItsDuty()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var nattelund = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");
        var all = $"{nattelund.Href}?max=all";

        // Duty 68 works G 4123 from Nättelund to Endlösa, without a dispatcher, and G 4124 back.
        var g4123 = Train(await server.GetDispatcherAsync(all, Cancellation), "4123");
        var g4124 = Train(await server.GetDispatcherAsync(all, Cancellation), "4124");
        Assert.AreEqual(g4123.DriverDuty, g4124.DriverDuty);
        Assert.AreEqual("Planned", g4124.TrainState);
        Assert.DoesNotContain(a => a.Name == "assigndriver", g4124.Actions, "G 4124 is manned with its duty, on G 4123.");

        Assert.IsTrue((await server.ExecuteAsync(g4123.Actions.Single(a => a.Name == "assigndriver"), Cancellation)).Success);
        g4124 = Train(await server.GetDispatcherAsync(all, Cancellation), "4124");

        Assert.AreEqual("Manned", g4124.TrainState);
        Assert.DoesNotContain(a => a.Name == "assigndriver", g4124.Actions);
        Assert.Contains(a => a.Name == "accept", g4124.Actions, "The driver at Endlösa can be let go.");
        var broker = server.Services.GetRequiredService<Brokers.IBroker>();
        Assert.IsFalse(broker.TrainSections.Any(s => s.Previous is null && s.Departure.At is Trains.Station && s.Departure.Train.EarlierInDuty.Count > 0),
            "Where a dispatcher is, the manning is checked again.");

        static TrainSectionData Train(DispatcherData data, string number) =>
            data.Departures.Concat(data.Arrivals).First(s => s.OperatingDay == 2 && s.Train.EndsWith(number, StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task CancelingATrainToWhereNoDispatcherIs_CancelsItsReturnTrain()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var nattelund = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");
        var all = $"{nattelund.Href}?max=all";

        // G 4123 runs from Nättelund to Endlösa, without a dispatcher, and G 4124 returns from there in the same duty.
        var g4123 = await TrainAsync("4123");
        Assert.IsTrue((await server.ExecuteAsync(g4123.Actions.Single(a => a.Name == "cancel"), Cancellation)).Success);

        Assert.AreEqual("Canceled", (await TrainAsync("4124")).TrainState);
        Assert.AreEqual("Planned", (await TrainAsync("4123", day: 3)).TrainState, "Canceled for that session only.");
        Assert.AreEqual("Planned", (await TrainAsync("4124", day: 3)).TrainState, "Canceled for that session only.");
        var undo = (await TrainAsync("4123")).Actions.Single(a => a.Name == "undotrainstate");
        Assert.IsTrue((await server.ExecuteAsync(undo, Cancellation)).Success);
        Assert.AreEqual("Planned", (await TrainAsync("4124")).TrainState, "Undoing the cancel brings the return train back.");

        async Task<TrainSectionData> TrainAsync(string number, int day = 2)
        {
            var data = await server.GetDispatcherAsync(all, Cancellation);
            return data.Departures.Concat(data.Arrivals).First(s => s.OperatingDay == day && s.Train.EndsWith(number, StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public async Task AWeekdayClock_ShowsTheWeekdayAndTheTrainsOfItsSession()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.OnWeekday(DayOfWeek.Tuesday, TimeSpan.FromHours(8)));
        var nattelund = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");

        var dispatcher = await server.GetDispatcherAsync(nattelund.Href, Cancellation);
        var page = await server.GetStationDisplayAsync($"{nattelund.Href}/display", Cancellation);

        Assert.IsNull(dispatcher.Problem, "The plan's first session is on Monday, so Tuesday is session 2.");
        Assert.AreEqual(new ClockData { OperatingDay = 0, Weekday = "Tuesday", Time = "08:00", State = "NotStarted", IsRunning = false }, dispatcher.Clock);
        Assert.AreEqual("Ti", page.Clock?.Day);
    }

    [TestMethod]
    public async Task TheStationPage_IsLaidOutAndWordedByTheServer()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var nattelund = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Nlu");

        var page = await server.GetStationDisplayAsync($"{nattelund.Href}/display?max=all&view=neighbour", Cancellation);

        Assert.AreEqual("sv", page.PreferredLanguage);
        Assert.AreEqual(new ClockDisplayData { Day = "Dag 2", Time = "05:00", State = "Ej startad", IsRunning = false }, page.Clock);
        Assert.IsTrue(page.Lists.Count > 1);
        Assert.IsTrue(page.Lists.All(l => l.Heading is not null), "Each neighbour's list is headed by its name.");
        var rows = page.Lists.SelectMany(l => l.Rows).ToList();
        var g4123 = rows.First(r => r.Train.EndsWith("4123", StringComparison.Ordinal) && r.TrainNotes.Contains("Dag 2"));
        var g4124 = rows.First(r => r.Train.EndsWith("4124", StringComparison.Ordinal) && r.TrainNotes.Contains("Dag 2"));
        Assert.AreEqual("Ej bemannad", g4123.State);
        Assert.AreEqual("till Endlösa", g4123.OtherEnd);
        var man = g4123.Buttons.Single(b => b.Action.Name == "assigndriver");
        Assert.AreEqual(("68", "Bemannat: förartjänst 68"), (man.Label, man.Text));
        Assert.DoesNotContain(b => b.Action.Name == "assigndriver", g4124.Buttons, "G 4124 is manned with its duty.");
        using var invalidView = await server.CreateClient().GetAsync($"{nattelund.Href}/display?view=train", Cancellation);
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, invalidView.StatusCode);
    }

    [TestMethod]
    public async Task ATrain_ShowsWhereItsRunStartsAndEnds()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        var spiten = await server.GetDispatcherAsync($"{(await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Spn").Href}?max=all", Cancellation);

        // L 410 starts at Spiten and runs to Tveiten, beyond the Rise it is cleared to.
        var l410 = spiten.Departures.First(s => s.Train.EndsWith("L410", StringComparison.Ordinal));

        Assert.AreEqual("Spn", l410.TrainOrigin!.Signature);
        Assert.AreEqual("Tve", l410.TrainDestination!.Signature);
        Assert.AreEqual("Rse", l410.ToPlace!.Signature);
    }

    [TestMethod]
    public async Task ThePanes_AreLaidOutByTheSidesOfTheStation()
    {
        // At Mohult, Nättelund is to the left; Sura by (3 km) and Rise (13 km) are to the right.
        await using var server = new DispatchServer(arrangePlan: plan =>
        {
            foreach (var stretch in plan.Timetable.Layout.TrackStretches)
            {
                var other = stretch.Start.Signature == "Mot" ? stretch.End.Signature : stretch.End.Signature == "Mot" ? stretch.Start.Signature : null;
                var side = other == "Nlu" ? Models.Layouts.ExitSide.Left : other is "Sub" or "Rse" ? Models.Layouts.ExitSide.Right : Models.Layouts.ExitSide.Undefined;
                if (stretch.Start.Signature == "Mot") stretch.StartSide = side;
                else if (stretch.End.Signature == "Mot") stretch.EndSide = side;
            }
        });
        server.Time.Changed(Day2At0500);
        var mohult = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Mot");

        var perNeighbour = await server.GetDispatcherAsync($"{mohult.Href}?per=neighbour", Cancellation);
        var oneList = await server.GetDispatcherAsync(mohult.Href, Cancellation);

        Assert.AreEqual("Left: Nlu | Right: Sub Rse", string.Join(" | ", perNeighbour.Sides.Select(s => $"{s.Side}: {string.Join(" ", s.Panes.Select(p => p.Signature))}")));
        Assert.IsEmpty(oneList.Sides, "One list has no sides.");
    }

    [TestMethod]
    public async Task AStoppedClock_IsShownAsNotRunning()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0800);
        server.Time.StateChanged(ClockState.Stopped);

        var spiten = await DispatcherAsync(server, "Spn");

        Assert.AreEqual("Stopped", spiten.Clock.State);
        Assert.IsFalse(spiten.Clock.IsRunning);
    }

    [TestMethod]
    public async Task AClockWithoutDays_CannotShowTrainsOfAPlanWhereTheDayMatters()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(ClockTime.WithoutDay(TimeSpan.FromHours(8)));

        var spiten = await DispatcherAsync(server, "Spn");

        Assert.AreEqual("OperatingDayUnknown", spiten.Problem);
        Assert.IsEmpty(spiten.Arrivals);
        Assert.IsEmpty(spiten.Departures);
    }

    [TestMethod]
    public async Task TheManualClock_StartsAtThePlansFirstSessionAndIsStepped()
    {
        await using var server = new DispatchServer(manualClock: true);
        var start = (await DispatcherAsync(server, "Spn")).Clock;

        var clock = server.Services.GetRequiredService<ManualClock>();
        clock.Step(TimeSpan.FromMinutes(10));
        clock.StartOrStop();
        var stepped = (await DispatcherAsync(server, "Spn")).Clock;

        Assert.AreEqual(new ClockData { OperatingDay = 1, Time = "05:00", State = "Stopped", IsRunning = false }, start);
        Assert.AreEqual(new ClockData { OperatingDay = 1, Time = "05:10", State = "Running", IsRunning = true }, stepped);
    }

    [TestMethod]
    public async Task ATrain_IsDispatchedFromStartToEnd()
    {
        await using var server = new DispatchServer();
        server.Time.Changed(Day2At0500);
        server.Time.StateChanged(ClockState.Running);
        var dispatchers = await server.GetDispatchersAsync(Cancellation);

        // A train starting at a station and running to the next one, among the trains ahead.
        var (from, to, section) = await FirstTrainBetweenTwoDispatchersAsync(server, dispatchers);

        await ActAsync(server, from, section.Id, "assigndriver");
        await ActAsync(server, from, section.Id, "request");
        await ActAsync(server, to, section.Id, "accept");
        await ActAsync(server, from, section.Id, "depart");
        await PassEverySignalAsync(server, dispatchers, section.Id);
        var arrived = await ActAsync(server, to, section.Id, "arrive");

        Assert.AreEqual("Arrived", arrived.TrainSection!.State);
        var arrivals = (await server.GetDispatcherAsync(to.Href, Cancellation)).Arrivals;
        Assert.DoesNotContain(s => s.Id == section.Id, arrivals, "An arrived train leaves the arrivals.");
    }

    private async Task<DispatcherData> DispatcherAsync(DispatchServer server, string signature)
    {
        var summary = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == signature);
        return await server.GetDispatcherAsync(summary.Href, Cancellation);
    }

    private async Task<(DispatcherSummaryData From, DispatcherSummaryData To, TrainSectionData Section)> FirstTrainBetweenTwoDispatchersAsync(
        DispatchServer server, IReadOnlyList<DispatcherSummaryData> dispatchers)
    {
        foreach (var from in dispatchers)
        {
            var data = await server.GetDispatcherAsync(from.Href, Cancellation);
            var section = data.Departures.FirstOrDefault(s =>
                s.IsDelayed == false && s.Kind == "Normal" && s.From == from.Signature &&
                s.Actions.Any(a => a.Name == "assigndriver") &&
                dispatchers.Any(d => d.Signature == s.To));
            if (section is not null) return (from, dispatchers.Single(d => d.Signature == section.To), section);
        }
        throw new AssertFailedException("No train runs between two dispatchers among the trains ahead.");
    }

    private async Task<ActionResultData> ActAsync(DispatchServer server, DispatcherSummaryData dispatcher, int sectionId, string actionName)
    {
        var data = await server.GetDispatcherAsync(dispatcher.Href, Cancellation);
        var section = data.Departures.Concat(data.Arrivals).First(s => s.Id == sectionId);
        var action = section.Actions.SingleOrDefault(a => a.Name == actionName)
            ?? throw new AssertFailedException($"{dispatcher.Signature} cannot {actionName} {section.Train}; it can {string.Join(", ", section.Actions.Select(a => a.Name))}.");
        var result = await server.ExecuteAsync(action, Cancellation);
        Assert.IsTrue(result.Success, result.Error);
        return result;
    }

    private async Task PassEverySignalAsync(DispatchServer server, IReadOnlyList<DispatcherSummaryData> dispatchers, int sectionId)
    {
        while (await PassActionAsync(server, dispatchers, sectionId) is { } pass)
        {
            Assert.IsTrue((await server.ExecuteAsync(pass, Cancellation)).Success);
        }
    }

    private async Task<ActionData?> PassActionAsync(DispatchServer server, IReadOnlyList<DispatcherSummaryData> dispatchers, int sectionId)
    {
        foreach (var dispatcher in dispatchers)
        {
            var data = await server.GetDispatcherAsync(dispatcher.Href, Cancellation);
            var pass = data.Departures.Concat(data.Arrivals)
                .Where(s => s.Id == sectionId)
                .SelectMany(s => s.Actions)
                .FirstOrDefault(a => a.Name == "pass");
            if (pass is not null) return pass;
        }
        return null;
    }
}
