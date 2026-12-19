using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Mapping;
using Tellurian.Trains.Dispatch.Utilities;
using Tellurian.Trains.Models.Timetables;
using ModelLayout = Tellurian.Trains.Models.Layouts.Layout;
using ModelStation = Tellurian.Trains.Models.Layouts.Station;
using ModelStationTrack = Tellurian.Trains.Models.Layouts.StationTrack;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;
using ModelTrackStretch = Tellurian.Trains.Models.Layouts.TrackStretch;
using ModelTrain = Tellurian.Trains.Models.Timetables.Train;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

// A train controller at a desk, working Bravo and Charlie beyond the junction Juliet: between the two, the
// controller has the train both among its departures and its arrivals, each row with its own buttons.
[TestClass]
public sealed class TrainControllerRowsTests
{
    private static readonly string[] GoOrNot = ["accept", "reject", "abort"];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task TheDepartureRowLetsTheTrainGo_AndTheArrivalRowMarksItsArrival()
    {
        var broker = new Broker(new TimetableBrokerDataProvider(Branch()), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        var desk = (StationDispatcher)broker.GetDispatchers().Single(d => d.Signature == "ZN");
        var section = broker.TrainSections.Single(s => s.Kind == TrainSectionKind.TrainController && s.Departure.Train.OperatingDay == 1);
        Assert.IsTrue(new ActionContext(section.Previous!, DispatchAction.AssignDriver, broker.GetDispatchers().Single(d => d.Signature == "J")).Execute().HasValue);
        Assert.IsTrue(new ActionContext(section.Previous!, DispatchAction.Request, broker.GetDispatchers().Single(d => d.Signature == "J")).Execute().HasValue);
        Assert.IsTrue(new ActionContext(section.Previous!, DispatchAction.Accept, desk).Execute().HasValue);
        Assert.IsTrue(new ActionContext(section.Previous!, DispatchAction.Depart, broker.GetDispatchers().Single(d => d.Signature == "J")).Execute().HasValue);

        var data = desk.ToData(ClockReading.None, Option<OperatingTime>.Success(new OperatingTime(1, TimeSpan.FromHours(8))), int.MaxValue, Panes.Station, []);

        var departure = data.Departures.Single(s => s.Id == section.Id);
        var arrival = data.Arrivals.Single(s => s.Id == section.Id);
        Assert.AreSequenceEqual(GoOrNot, departure.Actions.Select(a => a.Name).ToArray());
        Assert.IsTrue(departure.IsGoByPhone);
        Assert.IsEmpty(arrival.Actions, "The train is not on its way yet.");
    }

    // Juliet (manned) — Bravo — Charlie, the last two worked by the train controller "Zugleiter Nebenbahn" at a desk.
    private static Plan Branch()
    {
        var layout = new ModelLayout { Name = "Branch" };
        var juliet = (ModelStation)layout.Add(new ModelStation(1, "Juliet", "J") { IsManned = true });
        var bravo = (ModelStation)layout.Add(new ModelStation(2, "Bravo", "B"));
        var charlie = (ModelStation)layout.Add(new ModelStation(3, "Charlie", "C"));
        foreach (var station in new[] { juliet, bravo, charlie }) station.Add(new ModelStationTrack(station.Id * 10, "1"));
        layout.Add(new ModelTrackStretch(1, juliet, bravo, 10));
        layout.Add(new ModelTrackStretch(2, bravo, charlie, 10));
        var timetable = new ModelTimetable("Branch", layout);
        var zulu = timetable.CreateTrainController("Zugleiter Nebenbahn");
        Assert.IsTrue(timetable.SetTrainController(bravo, zulu));
        Assert.IsTrue(timetable.SetTrainController(charlie, zulu));
        timetable.DispatchStretches = timetable.CreateDispatchStretches();
        var category = new TrainCategory { Id = 1, Name = "P", Prefix = "P" };
        var train = new ModelTrain(1, category, 1) { Category = category, Sessions = Sessions.All };
        var start = Time.FromHourAndMinute(8, 0);
        _ = train.Add(new StationCall(1, juliet.Tracks[0], start, start) { IsArrival = true, IsDeparture = true });
        _ = train.Add(new StationCall(2, bravo.Tracks[0], start.AddMinutes(10), start.AddMinutes(12)) { IsArrival = true, IsDeparture = true });
        _ = train.Add(new StationCall(3, charlie.Tracks[0], start.AddMinutes(20), start.AddMinutes(20)) { IsArrival = true, IsDeparture = true });
        timetable.Add(train);
        return Plan.Create("Branch", timetable);
    }
}
