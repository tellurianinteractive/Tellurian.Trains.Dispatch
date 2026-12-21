using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Endpoints;
using Tellurian.Trains.Dispatch.Trains;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// What those who write clients find in the repository's folder Clients is what the server does.
[TestClass]
public sealed class ClientGuideTests
{
    private const string UpdateVariable = "UPDATE_API_DESCRIPTION";
    private static readonly string GuidePath = Path.Combine(AppContext.BaseDirectory, "Clients", "README.md");

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Cancellation => TestContext.CancellationToken;

    [TestMethod]
    public async Task TheDescriptionInTheRepository_IsTheServers()
    {
        var actual = await DescriptionAsync();
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            await File.WriteAllTextAsync(Path.Combine(RepositoryFolder(), "Clients", "openapi.json"), $"{actual.ReplaceLineEndings("\n")}\n", Cancellation);
            return;
        }

        var kept = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Clients", "openapi.json"), Cancellation);

        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(kept), JsonNode.Parse(actual)),
            $"The API has changed: run this test with {UpdateVariable}=1 to update Clients/openapi.json, and see whether the guide needs changing.");
    }

    [TestMethod]
    public async Task TheGuide_TellsOfEveryAddress()
    {
        var guide = await File.ReadAllTextAsync(GuidePath, Cancellation);
        using var description = JsonDocument.Parse(await DescriptionAsync());

        var missing = description.RootElement.GetProperty("paths").EnumerateObject().Select(path => path.Name).Where(path => !guide.Contains($"`{path}`", StringComparison.Ordinal));

        Assert.AreEqual(string.Empty, string.Join(", ", missing));
    }

    [TestMethod]
    public async Task TheGuide_TellsOfEveryActionStateAndEvent()
    {
        var guide = await File.ReadAllTextAsync(GuidePath, Cancellation);
        using var description = JsonDocument.Parse(await DescriptionAsync());
        var events = description.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject()
            .Select(schema => schema.Name).Where(name => name.EndsWith("Event", StringComparison.Ordinal)).Select(name => name[..^"Event".Length]).ToList();
        Assert.HasCount(7, events);
        string[] words =
        [
            .. typeof(ActionNames).GetFields(BindingFlags.Public | BindingFlags.Static).Select(name => (string)name.GetRawConstantValue()!),
            .. Enum.GetNames<DispatchState>(), .. Enum.GetNames<TrainState>(), .. Enum.GetNames<TrainSectionKind>(), .. Enum.GetNames<ClockState>(), .. Enum.GetNames<LineAgreementState>(),
            .. events,
        ];

        Assert.AreEqual(string.Empty, string.Join(", ", words.Distinct().Where(word => !guide.Contains($"`{word}`", StringComparison.Ordinal))));
    }

    // The line breaks in the texts are those of the computer it was built on.
    private async Task<string> DescriptionAsync()
    {
        await using var server = new DispatchServer();
        var description = await server.CreateClient().GetStringAsync(ApiDescriptionExtensions.Path, Cancellation);
        return description.Replace(@"\r\n", @"\n", StringComparison.Ordinal);
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.slnx").Length == 0) folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("The repository was not found.");
    }
}
