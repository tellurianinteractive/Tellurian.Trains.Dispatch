using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;
using FastclockState = Tellurian.Trains.MeetingApp.Contracts.Events.ClockState;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// What the Fastclock tells on its event stream, as the time for dispatching sees it.
[TestClass]
public sealed class FastclockEventPusherTests
{
    private static readonly GameTime Start = new(1, Weekday.Monday, "05:00");

    [TestMethod]
    public void TheGameTime_IsPushedWithTheSessionAsDays()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(2, Weekday.Tuesday, "07:43")));

        Assert.AreEqual(new TimeSpan(2, 7, 43, 0), time.Reading.Time);
    }

    [TestMethod]
    public void AClockWithoutWeekdays_PushesTheTimeWithoutDays()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(0, Weekday.NoDay, "23:59")));

        Assert.AreEqual(new TimeSpan(0, 23, 59, 0), time.Reading.Time);
    }

    [TestMethod]
    public void TheRealTimeShownWhilePaused_LeavesTheGameTime()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);
        pusher.Push(Configuration(isRealtime: false));
        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(1, Weekday.Monday, "06:10")));

        pusher.Push(new ClockTimeEvent(TimeKind.Real, new GameTime(0, Weekday.Saturday, "14:32")));

        Assert.AreEqual(new TimeSpan(1, 6, 10, 0), time.Reading.Time);
    }

    [TestMethod]
    public void TheRealTimeOfARealtimeClock_IsPushedWithoutDays()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);
        pusher.Push(Configuration(isRealtime: true));

        pusher.Push(new ClockTimeEvent(TimeKind.Real, new GameTime(0, Weekday.Saturday, "14:32")));

        Assert.AreEqual(new TimeSpan(0, 14, 32, 0), time.Reading.Time);
    }

    [TestMethod]
    public void AnUnreadableTime_IsNotPushed()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(1, Weekday.Monday, "25:00")));

        Assert.IsNull(time.Reading.Time);
    }

    [TestMethod]
    [DataRow(FastclockState.NotStarted, ClockState.NotStarted)]
    [DataRow(FastclockState.Running, ClockState.Running)]
    [DataRow(FastclockState.Stopped, ClockState.Stopped)]
    [DataRow(FastclockState.Paused, ClockState.Paused)]
    [DataRow(FastclockState.Break, ClockState.Break)]
    [DataRow(FastclockState.Completed, ClockState.Completed)]
    public void TheClocksState_IsPushed(FastclockState fastclockState, ClockState expected)
    {
        var time = new DispatchTime();
        time.StateChanged(expected == ClockState.Stopped ? ClockState.Running : ClockState.Stopped);
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockStateEvent(fastclockState));

        Assert.AreEqual(expected, time.Reading.State);
    }

    [TestMethod]
    public void OtherEvents_LeaveTheTime()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockConnectedEvent("Demo", "4.0.2", "127.0.0.1", 15));
        pusher.Push(new ClockMessageEvent("Coffee at ten."));
        pusher.Push(new ClockHeartbeatEvent(DateTimeOffset.UnixEpoch));

        Assert.AreEqual(ClockReading.None, time.Reading);
    }

    private static ClockConfigurationEvent Configuration(bool isRealtime) =>
        new(isRealtime, 5, Start, Start with { Time = "17:00" }, null, null, null, ShowRealTimeWhenPaused: true);
}
