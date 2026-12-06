using System.Text.Json;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Client.Tests;

// The source-generated JSON contracts that the server writes and the trimmed client reads.
[TestClass]
public sealed class DispatchJsonContextTests
{
    [TestMethod]
    public void DispatcherData_RoundTripsWithTheStationsView()
    {
        var data = new DispatcherData
        {
            Id = 1,
            Signature = "A",
            StationName = "Ahlby",
            PreferredLanguage = "sv",
            Self = "/api/v1/dispatchers/1",
            Events = "/api/v1/events?dispatcherId=1",
            Clock = new ClockData { OperatingDay = 2, Time = "08:00", State = "Stopped", IsRunning = false },
            Problem = "ClockTimeUnknown",
            Arrivals = [],
            Departures =
            [
                new TrainSectionData
                {
                    Id = 7,
                    Train = "TR P 1",
                    DriverDuty = "21",
                    TrainOrigin = new PlaceData("O", "Origo", true),
                    TrainDestination = new PlaceData("Z", "Zeta", true),
                    TrainState = "Running",
                    State = "Departed",
                    From = "A",
                    To = "C",
                    DepartureTrack = "1",
                    ArrivalTrack = "2",
                    ScheduledDeparture = "10:00",
                    ScheduledArrival = "10:05",
                    CurrentTrackStretch = 0,
                    TotalTrackStretches = 2,
                    Neighbour = new PlaceData("C", "Cedertorp", true),
                    FromPlace = new PlaceData("A", "Ahlby", true),
                    ToPlace = new PlaceData("U", "Udden", false),
                    Direction = new PlaceData("B", "Bergby", false),
                    IsDelayed = true,
                    Sequence = 1,
                    Actions = [new ActionData("pass", "Pass Bergby", "/api/v1/train-sections/7/actions/pass/0") { Target = "Bergby" }],
                },
            ],
        };

        var json = JsonSerializer.Serialize(data, DispatchJsonContext.Default.DispatcherData);
        var read = JsonSerializer.Deserialize(json, DispatchJsonContext.Default.DispatcherData)!;

        Assert.Contains("\"neighbour\":{\"signature\":\"C\",\"name\":\"Cedertorp\",\"hasDispatcher\":true}", json);
        Assert.Contains("\"direction\":{\"signature\":\"B\"", json);
        Assert.Contains("\"clock\":{\"operatingDay\":2,\"weekday\":null,\"time\":\"08:00\",\"state\":\"Stopped\",\"isRunning\":false}", json);
        Assert.Contains("\"isDelayed\":true", json);
        Assert.AreEqual(data.Clock, read.Clock);
        Assert.AreEqual("ClockTimeUnknown", read.Problem);
        var section = read.Departures.Single();
        Assert.IsTrue(section.IsDelayed);
        Assert.AreEqual(data.Departures[0].Neighbour, section.Neighbour);
        Assert.AreEqual(data.Departures[0].Direction, section.Direction);
        Assert.AreEqual(data.Departures[0].ToPlace, section.ToPlace);
        Assert.AreEqual(data.Departures[0].FromPlace, section.FromPlace);
        Assert.AreEqual(1, section.Sequence);
        Assert.AreEqual("21", section.DriverDuty);
        Assert.AreEqual("Origo", section.TrainOrigin!.Name);
        Assert.AreEqual("Zeta", section.TrainDestination!.Name);
        Assert.AreEqual("Bergby", section.Actions.Single().Target);
    }

    [TestMethod]
    public void AnEventSerializedAsItsOwnType_HasItsOwnProperties()
    {
        DispatchEvent evt = new DispatchStateChangedEvent
        {
            EventType = DispatchEventTypes.DispatchStateChanged,
            Timestamp = DateTimeOffset.UnixEpoch,
            TrainSectionId = 7,
            Train = "TR P 1",
            Action = "Depart",
            AffectedDispatcherIds = [1, 2],
            PreviousState = "Accepted",
            NewState = "Departed",
        };

        var json = JsonSerializer.Serialize(evt, evt.GetType(), DispatchJsonContext.Default);

        Assert.Contains("\"previousState\":\"Accepted\"", json);
        Assert.Contains("\"newState\":\"Departed\"", json);
    }
}
