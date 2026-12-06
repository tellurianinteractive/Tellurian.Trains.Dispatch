using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Models.Timetables;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

// Each train knows the driver duty that works it from its start, so its driver can be called when missing.
[TestClass]
public sealed class DriverDutyTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ATrain_HasTheDutyThatWorksIt()
    {
        var (_, trains) = await TrainsAsync();

        // Duty 21 starts at 02:20 with 4101, then works 4102.
        Assert.AreEqual("21", trains.First(t => t.Identity.Number == 4102 && t.OperatingDay == 2).DriverDuty);
    }

    [TestMethod]
    public async Task ATrain_KnowsWhereItsRunStartsAndEnds()
    {
        var (_, trains) = await TrainsAsync();

        // L 410 runs Spiten … Steinsnes vest → Triangeln → Tveiten; it is dispatched only as far as Triangeln.
        var l410 = trains.First(t => t.Identity.Number == 410 && t.OperatingDay == 2);

        Assert.AreEqual("Spn", l410.Origin!.Signature);
        Assert.AreEqual("Tve", l410.Destination!.Signature);
    }

    [TestMethod]
    public async Task EveryTrainWithADuty_HasOneOfTheDutiesWorkingIt()
    {
        var (plan, trains) = await TrainsAsync();
        var modelTrains = plan.Timetable.Trains.ToList();

        foreach (var train in trains.Where(t => t.OperatingDay == 2))
        {
            var identity = $"{train.Identity.Prefix}{train.Identity.Number}";
            var model = modelTrains.First(m => m.Identity.ToString()!.Replace(" ", "", StringComparison.Ordinal) == identity);
            var working = plan.DriverDutiesWorking(model).Select(d => d.Identity).ToList();
            if (working.Count == 0) Assert.IsNull(train.DriverDuty, $"{train.Identity} has no duty.");
            else Assert.Contains(train.DriverDuty, working, $"{train.Identity}");
        }
    }

    private async Task<(Plan Plan, List<Trains.Train> Trains)> TrainsAsync()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        var trains = await new TimetableBrokerDataProvider(plan).GetTrainsAsync(TestContext.CancellationToken);
        return (plan, [.. trains]);
    }
}
