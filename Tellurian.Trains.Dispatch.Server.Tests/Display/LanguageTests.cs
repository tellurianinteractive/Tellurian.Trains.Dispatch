using System.Net.Http.Json;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

// A page is in its station's language, or in the browser's when the station has none; one language is sent.
[TestClass]
public sealed class LanguageTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheStationsLanguage_GoesBeforeTheBrowsers()
    {
        Assert.AreEqual("sv", Translations.For("sv", ["da", "en"]).Language);
        Assert.AreEqual("da", Translations.For(null, ["fr", "da-DK", "en"]).Language, "The browser's first language with texts.");
        Assert.AreEqual("en", Translations.For("fi", ["fr"]).Language, "British English when neither has texts.");
    }

    [TestMethod]
    public async Task TheTexts_AreInOneLanguageChosenByTheRules()
    {
        await using var server = new DispatchServer();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("da-DK, en;q=0.5");
        var nattelund = (await server.GetDispatchersAsync(TestContext.CancellationToken)).Single(d => d.Signature == "Nlu");

        var browsers = await client.GetFromJsonAsync("/api/v1/texts", DispatchJsonContext.Default.TextsData, TestContext.CancellationToken);
        var stations = await client.GetFromJsonAsync($"{nattelund.Href}/texts", DispatchJsonContext.Default.TextsData, TestContext.CancellationToken);

        Assert.AreEqual(("da", "Stationer"), (browsers!.Language, browsers.Texts["Stations"]));
        Assert.AreEqual(("sv", "Byt station"), (stations!.Language, stations.Texts["ChangeStation"]), "Nättelund is Swedish.");
    }
}
