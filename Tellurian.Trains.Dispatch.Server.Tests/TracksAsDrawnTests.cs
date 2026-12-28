using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Diagrams;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;
using ExitSide = Tellurian.Trains.Models.Layouts.ExitSide;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// What the drawing of a station's tracks adds: warnings of tracks that don't lead to the line, and the way a train is cleared.
[TestClass]
public sealed class TracksAsDrawnTests
{
    private static readonly ClockTime Day2At0500 = ClockTime.InSession(2, TimeSpan.FromHours(5));

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task ATrackThatDoesNotLeadToTheLine_CanBeChosen_WithAWarning()
    {
        await using var server = new DispatchServer(arrangePlan: plan => plan.Layout.TrackPlans = [.. plan.Layout.OperationLocations.Select(location => WithLastTrackLoose(plan.Layout, location))]);
        server.Time.Changed(Day2At0500);
        var dispatcher = (await server.GetDispatchersAsync(Cancellation)).Single(d => d.Signature == "Mkd");
        var arrival = (await server.GetDispatcherAsync($"{dispatcher.Href}?max=all", Cancellation)).Arrivals.First(a => a.ArrivalTracks.Count > 1 && !a.ArrivalTracks[^1].IsSelected);

        Assert.IsTrue(arrival.ArrivalTracks[^1].IsUnreachable);
        Assert.IsTrue(arrival.ArrivalTracks.SkipLast(1).All(track => !track.IsUnreachable));
        Assert.DoesNotContain(note => note.Contains("ingen forbindelse", StringComparison.Ordinal), await NotesOfAsync());

        using var response = await server.CreateClient().PostAsync(arrival.ArrivalTracks[^1].Href, content: null, Cancellation);

        Assert.IsTrue((await response.Content.ReadFromJsonAsync(DispatchJsonContext.Default.ActionResultData, Cancellation))!.Success);
        Assert.Contains(note => note.Contains("ingen forbindelse", StringComparison.Ordinal), await NotesOfAsync());

        async Task<IReadOnlyList<string>> NotesOfAsync() =>
            (await server.GetStationDisplayAsync($"{dispatcher.Display}?max=all", Cancellation)).Lists.SelectMany(list => list.Rows).Single(row => row.Key == $"{arrival.Id}-a").StateNotes;
    }

    [TestMethod]
    public void TheTrackBetweenTheStationAndTheLine_IsReservedForATrainClearedOverBoth()
    {
        var (aby, bby) = (new OtherPlace("Aby", "A") { Id = 1 }, new OtherPlace("Bby", "B") { Id = 2 });
        var train = new Trains.Train(new Trains.Company("SJ", "SJ"), new Identity("IC", 1)) { Id = 1 };
        var other = new Trains.Train(new Trains.Company("SJ", "SJ"), new Identity("IC", 2)) { Id = 2 };
        var topology = new LayoutTopology(
            [
                new(1, OperationLocationKind.Station, "Aby", "A", 0, 0, [new(1, 11, "1"), new(1, 12, "2")])
                {
                    TrackPlan = new()
                    {
                        LocationId = 1,
                        Nodes = [new(1, 0, 0), new(2, 100, 0), new(3, 200, 0), new(4, 0, 50)],
                        Segments = [new(1, 1, 2) { StationTrackId = 11, Length = 100 }, new(2, 2, 3) { Length = 100 }, new(3, 4, 2) { StationTrackId = 12, Length = 100 }],
                        Passages = [new(2, 1, 2), new(2, 3, 2)],
                        Exits = [new(3, ExitSide.Right) { NeighbourId = 2 }],
                    },
                },
                new(2, OperationLocationKind.Station, "Bby", "B", 100, 0, []),
            ],
            [new(1, 2, [new(1, 2, 1)], TrafficSide.LeftHand, [], [])]);
        TrackUse standing = new StationTrackUse(train, true, aby, new Trains.StationTrack("1")) { Next = bby };
        TrackUse cleared = new LineTrackUse(train, false, aby, bby);
        TrackUse otherStanding = new StationTrackUse(other, true, aby, new Trains.StationTrack("2")) { Next = bby };
        var lead = new TrackLeadSection(1, 2);

        Assert.AreEqual(SectionState.Reserved, topology.ContentOf([], [standing, cleared]).Content.StateOf(lead));
        Assert.AreEqual(SectionState.Free, topology.ContentOf([], [standing]).Content.StateOf(lead), "not cleared yet");
        Assert.AreEqual(SectionState.Free, topology.ContentOf([], [otherStanding, cleared]).Content.StateOf(lead), "the line is another train's");
    }

    // Every scheduled track but the last leads to every neighbour.
    private static TrackPlan WithLastTrackLoose(Models.Layouts.Layout layout, OperationLocation location)
    {
        var tracks = location.Tracks.Where(track => track.IsScheduled).OrderBy(track => track.DisplayOrder).ToList();
        var neighbours = layout.TrackStretches.Where(s => s.StartId == location.Id || s.EndId == location.Id).Select(s => s.StartId == location.Id ? s.EndId : s.StartId).ToList();
        var plan = new TrackPlan { LocationId = location.Id };
        for (var i = 0; i < neighbours.Count; i++)
        {
            plan.Nodes.Add(new(1000 + i, i * 100, 0));
            plan.Exits.Add(new(1000 + i, ExitSide.Right) { NeighbourId = neighbours[i] });
        }
        for (var i = 0; i < tracks.Count; i++)
        {
            var (start, end, id) = (2 * i + 1, 2 * i + 2, 100 * (i + 1));
            plan.Nodes.Add(new(start, 0, i * 50));
            plan.Nodes.Add(new(end, 100, i * 50));
            plan.Segments.Add(new(id, start, end) { StationTrackId = tracks[i].Id, Length = 100 });
            if (i == tracks.Count - 1) break;
            for (var n = 0; n < neighbours.Count; n++)
            {
                plan.Segments.Add(new(id + n + 1, end, 1000 + n) { Length = 100 });
                plan.Passages.Add(new(end, id, id + n + 1));
            }
        }
        return plan;
    }
}
