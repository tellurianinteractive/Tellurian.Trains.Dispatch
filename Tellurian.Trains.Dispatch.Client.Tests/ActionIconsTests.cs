using Tellurian.Trains.Dispatch.Client.Components;

namespace Tellurian.Trains.Dispatch.Client.Tests;

// Every action a dispatcher can be offered is shown as an icon of its own.
[TestClass]
public sealed class ActionIconsTests
{
    // The action names of the API (DispatchAction and LineAgreementAction in lower case).
    private static readonly string[] ActionNamesOfTheApi =
        ["request", "requestothertrack", "accept", "reject", "revoke", "depart", "pass", "arrive", "clear", "assigndriver", "start", "cancel", "abort", "complete", "undotrainstate", "propose"];

    [TestMethod]
    public void EveryAction_HasAnIconOfItsOwn()
    {
        var icons = ActionNamesOfTheApi.Select(ActionIcons.Of).ToList();

        Assert.DoesNotContain(ActionIcons.Of("unknown"), icons, "No action falls back to the default icon.");
        Assert.HasCount(ActionNamesOfTheApi.Length, icons.Distinct());
    }
}
