using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;
using FastclockState = Tellurian.Trains.MeetingApp.Contracts.Events.ClockState;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// What the Fastclock tells on its event stream, as the time for dispatching sees it.
[TestClass]
public sealed class FastclockEventPusherTests
{
    private static readonly GameTime Start = new(1, Weekday.NoDay, "05:00");

    [TestMethod]
    public void TheGameTimeOfASessionClock_IsPushedWithItsSession()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(2, Weekday.NoDay, "07:43")));

        Assert.AreEqual(ClockTime.InSession(2, new TimeSpan(7, 43, 0)), time.Reading.Time);
    }

    [TestMethod]
    [DataRow(Weekday.Monday, DayOfWeek.Monday)]
    [DataRow(Weekday.Tuesday, DayOfWeek.Tuesday)]
    [DataRow(Weekday.Wednesday, DayOfWeek.Wednesday)]
    [DataRow(Weekday.Thursday, DayOfWeek.Thursday)]
    [DataRow(Weekday.Friday, DayOfWeek.Friday)]
    [DataRow(Weekday.Saturday, DayOfWeek.Saturday)]
    [DataRow(Weekday.Sunday, DayOfWeek.Sunday)]
    public void TheGameTimeOfAWeekdayClock_IsPushedWithItsWeekday(Weekday weekday, DayOfWeek expected)
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(0, weekday, "07:43")));

        Assert.AreEqual(ClockTime.OnWeekday(expected, new TimeSpan(7, 43, 0)), time.Reading.Time);
    }

    [TestMethod]
    public void TheGameTimeOfAClockWithoutDays_IsPushedWithoutDay()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(0, Weekday.NoDay, "23:59")));

        Assert.AreEqual(ClockTime.WithoutDay(new TimeSpan(23, 59, 0)), time.Reading.Time);
    }

    [TestMethod]
    public void RealTime_IsNeverPushed()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);
        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(1, Weekday.NoDay, "06:10")));

        pusher.Push(new ClockTimeEvent(TimeKind.Real, new GameTime(0, Weekday.Saturday, "14:32")));

        Assert.AreEqual(ClockTime.InSession(1, new TimeSpan(6, 10, 0)), time.Reading.Time);
    }

    [TestMethod]
    public void RealTimeOfARealtimeClock_IsNeverPushedEither()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);
        pusher.Push(new ClockConfigurationEvent(IsRealtime: true, 1, Start, Start with { Time = "17:00" }, null, null, null, ShowRealTimeWhenPaused: false));

        pusher.Push(new ClockTimeEvent(TimeKind.Real, new GameTime(0, Weekday.Saturday, "14:32")));

        Assert.IsNull(time.Reading.Time);
    }

    [TestMethod]
    public void AnUnreadableTime_IsNotPushed()
    {
        var time = new DispatchTime();
        var pusher = new FastclockEventPusher(time);

        pusher.Push(new ClockTimeEvent(TimeKind.Game, new GameTime(1, Weekday.NoDay, "25:00")));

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

        pusher.Push(new ClockConnectedEvent("Demo", "4.1.1", "127.0.0.1", 15));
        pusher.Push(new ClockMessageEvent("Coffee at ten."));
        pusher.Push(new ClockHeartbeatEvent(DateTimeOffset.UnixEpoch));

        Assert.AreEqual(ClockReading.None, time.Reading);
    }
}
