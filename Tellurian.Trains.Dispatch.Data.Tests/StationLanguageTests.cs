using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Timetables;
using Tellurian.Trains.Models.Timetables.Json;

namespace Tellurian.Trains.Dispatch.Data.Tests;

// Each station's dispatcher works in the language of the country the station lies in, as the plan states it.
[TestClass]
public sealed class StationLanguageTests
{
    private const string VarnamoPlanFile = "TestData/Varnamo-Moduldagar.json";
    private static readonly string[] DanishSwedishAndNorwegian = ["da", "sv", "nb"];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task EachStation_HasTheFirstLanguageOfItsCountry()
    {
        var (plan, stations) = await StationsAsync();
        var locations = plan.Timetable.Layout.OperationLocations.ToDictionary(l => l.Id);

        foreach (var station in stations)
        {
            var country = plan.Timetable.Layout.CountryById(locations[station.Id].CountryId);
            var expected = country?.PrimaryLanguage is { Length: > 0 } language ? language : plan.Timetable.DefaultLanguage;
            Assert.AreEqual(expected, station.PreferredLanguage, station.Name);
        }
    }

    [TestMethod]
    public async Task TheVarnamoPlan_HasDanishSwedishAndNorwegianStations()
    {
        var (_, stations) = await StationsAsync();

        var languages = stations.Select(s => s.PreferredLanguage).Distinct().ToList();

        CollectionAssert.IsSubsetOf(DanishSwedishAndNorwegian, languages, string.Join(", ", stations.Select(s => $"{s.Signature} {s.PreferredLanguage}")));
    }

    private async Task<(Plan Plan, List<Station> Stations)> StationsAsync()
    {
        var plan = PlanFile.Read(await File.ReadAllTextAsync(VarnamoPlanFile, TestContext.CancellationToken));
        var places = await new TimetableBrokerDataProvider(plan).GetOperationPlacesAsync(TestContext.CancellationToken);
        return (plan, [.. places.OfType<Station>()]);
    }
}
