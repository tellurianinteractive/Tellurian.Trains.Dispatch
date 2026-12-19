using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Models.Layouts;
using Tellurian.Trains.Models.Timetables;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

[TestClass]
public sealed class LayoutMapTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";

    public TestContext TestContext { get; set; } = null!;

    // At Värnamo, trains ran on the right from Skovborg in Denmark to Lekby in Sweden, and on the left from there on.
    [TestMethod]
    public async Task DoubleTrack_IsRightHandToLekby_AndLeftHandBeyondIt()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        var topology = (await new TimetableBrokerDataProvider(plan).GetLayoutMapAsync(TestContext.CancellationToken))!.Topology;

        string LinesWith(TrafficSide side) => string.Join(' ', topology.Lines
            .Where(line => line.Tracks.Count > 1 && line.TrafficSide == side)
            .Select(line => $"{topology.PlaceOf(line.FromLocationId)!.Signature}-{topology.PlaceOf(line.ToLocationId)!.Signature}"));

        Assert.AreEqual("Sbg-Ful Ful-Mkd Mkd-Lek", LinesWith(TrafficSide.RightHand));
        Assert.AreEqual("Lek-Gdö Gdö-Tby Tby-R R-Nlu", LinesWith(TrafficSide.LeftHand));
    }

    [TestMethod]
    public async Task PlacesHaveTheirScheduledTracksOnly()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        var locations = plan.Timetable.Layout.OperationLocations.ToDictionary(location => location.Id);
        Assert.IsTrue(locations.Values.Any(location => location.Tracks.Any(track => !track.IsScheduled)), "The plan has tracks that are not scheduled.");

        var places = (await new TimetableBrokerDataProvider(plan).GetLayoutMapAsync(TestContext.CancellationToken))!.Topology.Places;

        foreach (var place in places)
        {
            var scheduled = locations[place.LocationId].Tracks.Where(track => track.IsScheduled).Select(track => track.Id).ToHashSet();
            if (scheduled.Count > 0) Assert.IsTrue(scheduled.SetEquals(place.Tracks.Select(track => track.StationTrackId)), place.Name);
        }
    }
}
