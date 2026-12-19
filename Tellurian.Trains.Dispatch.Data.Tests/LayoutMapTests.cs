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
}
