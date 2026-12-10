using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;
using DispatchStation = Tellurian.Trains.Dispatch.Trains.Station;
using DispatchTrainState = Tellurian.Trains.Dispatch.Trains.TrainState;
using ModelLayout = Tellurian.Trains.Models.Layouts.Layout;
using ModelStation = Tellurian.Trains.Models.Layouts.Station;
using ModelTimetable = Tellurian.Trains.Models.Timetables.Timetable;
using ModelTrain = Tellurian.Trains.Models.Timetables.Train;

namespace Tellurian.Trains.Dispatch.Data.Tests;

/// <summary>
/// A branch line worked by a train controller (Zugleitbetrieb): Mike (manned) — Juliet (manned junction) — Bravo —
/// Charlie — Echo, the last three unmanned stations worked by the train controller Zulu. Train 1 runs Mike–Echo,
/// standing at Bravo and running through Charlie; train 2 runs back Echo–Mike, starting at Echo.
/// The driver phones the controller, who gives the go and marks the arrival; at the junction, Juliet and the
/// controller agree as any two dispatchers.
/// </summary>
[TestClass]
public sealed class TrainControllerTests
{
    private const string Zulu = "ZN"; // The initials of "Zugleiter Nebenbahn", the signature of its desk.

    private static readonly string[] DownSections = ["M→J", "J→B", "B→C", "C→E"];
    private static readonly string[] UpSections = ["E→C", "C→B", "B→J", "J→M"];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AControllerAtADesk_IsADispatcherOfItsOwn()
    {
        var broker = await BrokerAsync(Branch());

        var desk = (StationDispatcher)broker.GetDispatchers().Single(d => d.Signature == Zulu);
        Assert.AreEqual("Zugleiter Nebenbahn", desk.Name);
        Assert.IsTrue(desk.Station.IsTrainController);
        Assert.IsEmpty(desk.Station.Tracks);
        Assert.AreSequenceEqual(new[] { "M", "J", Zulu }, broker.GetDispatchers().Select(d => d.Signature).ToArray(),
            "The unmanned stations the controller works have no dispatcher of their own.");
    }

    [TestMethod]
    public async Task EveryLocationOfTheController_EndsASection()
    {
        var broker = await BrokerAsync(Branch());

        var sections = SectionsOf(broker, 1);

        Assert.AreSequenceEqual(DownSections, sections.Select(Describe).ToArray());
        Assert.AreSequenceEqual(
            new[] { TrainSectionKind.Normal, TrainSectionKind.Normal, TrainSectionKind.TrainController, TrainSectionKind.TrainController },
            sections.Select(s => s.Kind).ToArray());
        Assert.AreEqual(Zulu, sections[1].ToStation!.Signature, "Juliet agrees with the controller at the junction.");
        Assert.IsTrue(sections[2..].All(s => s.FromStation!.Signature == Zulu && s.ToStation!.Signature == Zulu));
    }

    [TestMethod]
    public async Task OnTheBranch_TheControllerOnlyGivesTheGoAndMarksTheArrival()
    {
        var broker = await BrokerAsync(Branch());
        var sections = SectionsOf(broker, 1);
        RunToJuliet(broker, sections);

        // At the junction, as between any two dispatchers.
        Do(broker, sections[1], "J", DispatchAction.Request);
        Do(broker, sections[1], Zulu, DispatchAction.Accept);
        Do(broker, sections[1], "J", DispatchAction.Depart);
        Do(broker, sections[1], Zulu, DispatchAction.Arrive);

        // Between two locations of the controller.
        var bravoCharlie = sections[2];
        Assert.AreSequenceEqual(new[] { DispatchAction.Accept, DispatchAction.Reject, DispatchAction.Abort }, ActionsOf(broker, bravoCharlie, Zulu));
        Assert.IsNull(bravoCharlie.RequestingDispatcher, "The driver asks by phone.");
        Do(broker, bravoCharlie, Zulu, DispatchAction.Accept);
        Assert.AreEqual(DispatchState.Departed, bravoCharlie.State, "Accepting is the go.");
        Assert.AreSequenceEqual(new[] { DispatchAction.Arrive, DispatchAction.Abort }, ActionsOf(broker, bravoCharlie, Zulu));
        Do(broker, bravoCharlie, Zulu, DispatchAction.Arrive);

        Do(broker, sections[3], Zulu, DispatchAction.Accept);
        Do(broker, sections[3], Zulu, DispatchAction.Arrive);
        Assert.AreEqual(DispatchTrainState.Running, bravoCharlie.Departure.Train.State);
        Assert.IsTrue(sections.All(s => s.State == DispatchState.Arrived));
    }

    [TestMethod]
    public async Task ATrainRunningThrough_IsReportedInOneCall()
    {
        var broker = await BrokerAsync(Branch());
        var sections = SectionsOf(broker, 1);
        RunToJuliet(broker, sections);
        Do(broker, sections[1], "J", DispatchAction.Request);
        Do(broker, sections[1], Zulu, DispatchAction.Accept);
        Do(broker, sections[1], "J", DispatchAction.Depart);
        Do(broker, sections[1], Zulu, DispatchAction.Arrive);
        Do(broker, sections[2], Zulu, DispatchAction.Accept);

        // Charlie is passed: the go onward tells that the train has arrived there.
        await DoAsync(broker, sections[3], Zulu, DispatchAction.Accept, At(8, 31));

        Assert.AreEqual(DispatchState.Arrived, sections[2].State);
        Assert.AreEqual(DispatchState.Departed, sections[3].State);
        Assert.AreEqual(TimeSpan.FromHours(8) + TimeSpan.FromMinutes(31), sections[2].Arrival.ArrivedAt);
    }

    [TestMethod]
    public async Task ATrainComingOffTheLine_IsAgreedWithTheJunction_AndItsGoMarksTheArrivalBefore()
    {
        var broker = await BrokerAsync(Branch());
        var sections = SectionsOf(broker, 2);
        Assert.AreSequenceEqual(UpSections, sections.Select(Describe).ToArray());

        Do(broker, sections[0], Zulu, DispatchAction.AssignDriver);
        Do(broker, sections[0], Zulu, DispatchAction.Accept);
        Do(broker, sections[0], Zulu, DispatchAction.Arrive);
        Do(broker, sections[1], Zulu, DispatchAction.Accept);

        var bravoJuliet = sections[2];
        Assert.AreEqual(TrainSectionKind.Normal, bravoJuliet.Kind);
        Do(broker, bravoJuliet, Zulu, DispatchAction.Request);
        Do(broker, bravoJuliet, "J", DispatchAction.Accept);
        Do(broker, bravoJuliet, Zulu, DispatchAction.Depart);

        Assert.AreEqual(DispatchState.Arrived, sections[1].State, "The train ran through Bravo.");
        Do(broker, bravoJuliet, "J", DispatchAction.Arrive);
    }

    [TestMethod]
    public async Task ATrainStartingOnTheBranch_IsMannedByTheController()
    {
        var broker = await BrokerAsync(Branch());
        var first = SectionsOf(broker, 2)[0];

        Assert.AreEqual(Zulu, first.StartDispatcher!.Signature);
        Assert.AreSequenceEqual(new[] { DispatchAction.AssignDriver, DispatchAction.Cancel }, ActionsOf(broker, first, Zulu));
        Assert.IsEmpty(ActionsOf(broker, first, "J"));
    }

    [TestMethod]
    public async Task AControllerSittingAtTheJunction_ClearsTheTrainFromJulietOnward()
    {
        var branch = Branch();
        Assert.IsTrue(branch.Timetable.SetStation(branch.Timetable.TrainControllers.Single(), (ModelStation)branch.Timetable.Layout.OperationLocations.Single(l => l.Signature == "J")));
        var broker = await BrokerAsync(branch);

        var sections = SectionsOf(broker, 1);

        Assert.DoesNotContain(d => d.Signature == Zulu, broker.GetDispatchers(), "The controller works at Juliet's tablet.");
        Assert.AreSequenceEqual(
            new[] { TrainSectionKind.Normal, TrainSectionKind.TrainController, TrainSectionKind.TrainController, TrainSectionKind.TrainController },
            sections.Select(s => s.Kind).ToArray());
        Assert.IsTrue(sections[1..].All(s => s.FromStation!.Signature == "J" && s.ToStation!.Signature == "J"));
        RunToJuliet(broker, sections);
        Do(broker, sections[1], "J", DispatchAction.Accept);
        Do(broker, sections[1], "J", DispatchAction.Arrive);
    }

    [TestMethod]
    public async Task TheGoMarkingTheArrivalBefore_IsReplayedFromTheRegister()
    {
        var recorded = new InMemoryTrainRegisterProvider();
        var broker = new Broker(new TimetableBrokerDataProvider(Branch()), recorded, NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        var sections = SectionsOf(broker, 2);
        await DoAsync(broker, sections[0], Zulu, DispatchAction.AssignDriver, At(8, 55));
        await DoAsync(broker, sections[0], Zulu, DispatchAction.Accept, At(9, 0));
        await DoAsync(broker, sections[1], Zulu, DispatchAction.Accept, At(9, 12));

        var register = new IdsOfRestarted(recorded, broker.TrainSections.ToDictionary(s => s.Id, Key));
        var restarted = new Broker(new TimetableBrokerDataProvider(Branch()), register, NullLogger<Broker>.Instance);
        register.Restarted = restarted;
        await restarted.InitAsync(isRestart: true, TestContext.CancellationToken);

        var replayed = SectionsOf(restarted, 2);
        Assert.AreEqual(DispatchState.Arrived, replayed[0].State, "The go from Charlie marked the arrival there.");
        Assert.AreEqual(TimeSpan.FromHours(9) + TimeSpan.FromMinutes(12), replayed[0].Arrival.ArrivedAt);
        Assert.AreEqual(DispatchState.Departed, replayed[1].State);
    }

    private static (int, int, int) Key(TrainSection section) =>
        (section.Departure.Train.Identity.Number, section.Departure.Train.OperatingDay, section.Departure.SequenceNumber);

    // In a new process the timetable gets the same ids; here, in the same process, it gets new ones, so the entries
    // are read with the ids of the same sections in the restarted broker.
    private sealed class IdsOfRestarted(ITrainRegisterProvider recorded, Dictionary<int, (int, int, int)> keysOfRecorded) : ITrainRegisterProvider
    {
        public Broker? Restarted { get; set; }
        public bool HasEntries => recorded.HasEntries;
        public Task RecordAsync(Register.TrainRegisterEntry entry, CancellationToken cancellationToken = default) => recorded.RecordAsync(entry, cancellationToken);
        public Task ClearAsync(CancellationToken cancellationToken = default) => recorded.ClearAsync(cancellationToken);

        public async Task<IReadOnlyList<Register.TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default)
        {
            var newIds = Restarted!.TrainSections.ToDictionary(Key, s => s.Id);
            var entries = await recorded.ReadAsync(cancellationToken);
            return [.. entries.Select(entry => entry is Register.TrainActionEntry done && keysOfRecorded.TryGetValue(done.SectionId, out var key)
                ? done with { SectionId = newIds[key] }
                : entry)];
        }
    }

    private static string Describe(TrainSection section) => $"{section.From.Signature}→{section.To.Signature}";

    private static OperatingTime At(int hour, int minute) => new(1, new TimeSpan(hour, minute, 0));

    private async Task<Broker> BrokerAsync(Plan plan)
    {
        var broker = new Broker(new TimetableBrokerDataProvider(plan), new InMemoryCompositeStateProvider(), NullLogger<Broker>.Instance);
        await broker.InitAsync(isRestart: false, TestContext.CancellationToken);
        return broker;
    }

    private static List<TrainSection> SectionsOf(Broker broker, int trainNumber) =>
        [.. broker.TrainSections
            .Where(s => s.Departure.Train.Identity.Number == trainNumber && s.Departure.Train.OperatingDay == 1)
            .OrderBy(s => s.Departure.SequenceNumber)];

    private static IDispatcher Dispatcher(Broker broker, string signature) => broker.GetDispatchers().Single(d => d.Signature == signature);

    private static List<ActionContext> ContextsOf(Broker broker, TrainSection section, string signature) =>
        [.. broker.GetActionsFor(section, Dispatcher(broker, signature))];

    private static DispatchAction[] ActionsOf(Broker broker, TrainSection section, string signature) =>
        [.. ContextsOf(broker, section, signature).Select(a => a.Action)];

    private static void Do(Broker broker, TrainSection section, string signature, DispatchAction action)
    {
        var context = ContextsOf(broker, section, signature).FirstOrDefault(a => a.Action == action);
        Assert.IsNotNull(context, $"{signature} cannot {action} {section} in state {section.State}.");
        var result = context.Execute();
        Assert.IsTrue(result.HasValue, result.Error);
    }

    private async Task DoAsync(Broker broker, TrainSection section, string signature, DispatchAction action, OperatingTime at)
    {
        var context = ContextsOf(broker, section, signature).FirstOrDefault(a => a.Action == action);
        Assert.IsNotNull(context, $"{signature} cannot {action} {section} in state {section.State}.");
        var result = await broker.ExecuteAsync(context, at, TestContext.CancellationToken);
        Assert.IsTrue(result.HasValue, result.Error);
    }

    private static void RunToJuliet(Broker broker, List<TrainSection> sections)
    {
        Do(broker, sections[0], "M", DispatchAction.AssignDriver);
        Do(broker, sections[0], "M", DispatchAction.Request);
        Do(broker, sections[0], "J", DispatchAction.Accept);
        Do(broker, sections[0], "M", DispatchAction.Depart);
        Do(broker, sections[0], "J", DispatchAction.Arrive);
    }

    // The branch, with Zulu at a desk of its own.
    private static Plan Branch()
    {
        var layout = new ModelLayout { Name = "Branch" };
        var mike = (ModelStation)layout.Add(new ModelStation(1, "Mike", "M") { IsManned = true });
        var juliet = (ModelStation)layout.Add(new ModelStation(2, "Juliet", "J") { IsManned = true });
        var bravo = (ModelStation)layout.Add(new ModelStation(3, "Bravo", "B"));
        var charlie = (ModelStation)layout.Add(new ModelStation(4, "Charlie", "C"));
        var echo = (ModelStation)layout.Add(new ModelStation(5, "Echo", "E"));
        List<ModelStation> all = [mike, juliet, bravo, charlie, echo];
        foreach (var location in all)
        {
            location.Add(new Models.Layouts.StationTrack(location.Id * 10 + 1, "1"));
            location.Add(new Models.Layouts.StationTrack(location.Id * 10 + 2, "2"));
        }
        for (var i = 0; i < all.Count - 1; i++) layout.Add(new Models.Layouts.TrackStretch(i + 1, all[i], all[i + 1], 10));

        var timetable = new ModelTimetable("Branch", layout);
        var zulu = timetable.CreateTrainController("Zugleiter Nebenbahn");
        foreach (var station in new[] { bravo, charlie, echo }) Assert.IsTrue(timetable.SetTrainController(station, zulu));
        timetable.DispatchStretches = timetable.CreateDispatchStretches();
        Run(timetable, 1, (mike, 0, 0), (juliet, 10, 12), (bravo, 20, 22), (charlie, 30, 30), (echo, 40, 40));
        Run(timetable, 2, (echo, 60, 60), (charlie, 70, 72), (bravo, 80, 80), (juliet, 90, 92), (mike, 100, 100));
        return Plan.Create("Branch", timetable);
    }

    // A train with (arrival, departure) in minutes after 08:00, stopping at its first and last calls and where it stands.
    private static void Run(ModelTimetable timetable, int number, params (ModelStation Location, int Arrival, int Departure)[] calls)
    {
        var category = new TrainCategory { Id = 1, Name = "P", Prefix = "P" };
        var train = new ModelTrain(number, category, number) { Category = category, Sessions = Sessions.All };
        var start = Time.FromHourAndMinute(8, 0);
        for (var i = 0; i < calls.Length; i++)
        {
            var (location, arrival, departure) = calls[i];
            var stops = i == 0 || i == calls.Length - 1 || arrival != departure;
            _ = train.Add(new StationCall(number * 10 + i, location.Tracks[number - 1], start.AddMinutes(arrival), start.AddMinutes(departure)) { IsArrival = stops, IsDeparture = stops });
        }
        timetable.Add(train);
    }
}
