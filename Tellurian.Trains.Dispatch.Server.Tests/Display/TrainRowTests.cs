using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Tests.Display;

// The texts of a train in a station's list, in the station's language.
[TestClass]
public sealed class TrainRowTests
{
    private static readonly PlaceData Skovborg = new("Sbg", "Skovborg", true);
    private static readonly PlaceData Fullerup = new("Ful", "Fullerup", true);
    private static readonly Translations Danish = Translations.For("da", []);

    [TestMethod]
    public void ATrainNotManned_IsShownAsNotManned()
    {
        var row = Row(Section() with { DriverDuty = "68", Actions = [new ActionData("assigndriver", "AssignDriver", "/x")] });

        Assert.AreEqual("Ikke bemandet", row.State);
        Assert.IsEmpty(row.StateNotes);
        Assert.AreEqual("68", row.Buttons.Single().Label, "The duty to call.");
    }

    [TestMethod]
    public void ARunningTrain_ShowsWhereItDepartedFrom()
    {
        var row = Row(Section() with { TrainState = "Running", DepartedFrom = Skovborg });

        Assert.AreEqual("Ikke anmodet", row.State);
        Assert.AreEqual("Afgået fra Skovborg", row.StateNotes.Single());
    }

    [TestMethod]
    public void ARow_TellsTheStatesForTheGuisStyling()
    {
        var row = Row(Section() with { TrainState = "Canceled", IsDelayed = true });

        Assert.AreEqual((false, true, "None", "Canceled", "Afgang"), (row.IsArrival, row.IsDelayed, row.DispatchState, row.TrainState, row.ArrivalOrDeparture));
    }

    [TestMethod]
    public void ATrainControllersGo_IsMayDepart()
    {
        var go = Row(Section() with { Kind = "TrainController", IsGoByPhone = true, Neighbour = Fullerup, Actions = [new ActionData("accept", "Accept", "/x")] });
        var departed = Row(Section() with { IsGoByPhone = true, Neighbour = Skovborg, Actions = [new ActionData("depart", "Depart", "/x")] });

        Assert.AreEqual("Må afgå", go.Buttons.Single().Text);
        Assert.AreEqual("føreren ringer", go.OtherEndNotes.Single(), "Rather than cleared internally.");
        Assert.AreEqual("Må afgå", departed.Buttons.Single().Text, "The controller lets the train go from a location they work.");
    }

    [TestMethod]
    public void AcceptingATrainFromALocationOfATrainController_IsAccepting()
    {
        var row = Row(Section() with { IsGoByPhone = true, Neighbour = Skovborg, Actions = [new ActionData("accept", "Accept", "/x")] });

        Assert.AreEqual("Godkend", row.Buttons.Single().Text);
    }

    private static TrainRowData Row(TrainSectionData section) => new TrainListItem(section, IsArrival: false, StationSignature: "Ful").ToRowData(Danish);

    private static TrainSectionData Section() => new()
    {
        Id = 1,
        Train = "DBCSC G8631",
        TrainState = "Planned",
        State = "None",
        From = "Ful",
        To = "Isy",
        DepartureTrack = "1",
        ArrivalTrack = "1",
        ScheduledDeparture = "07:00",
        ScheduledArrival = "07:10",
        CurrentTrackStretch = 0,
        TotalTrackStretches = 1,
        Actions = [],
        Neighbour = Fullerup,
    };
}
