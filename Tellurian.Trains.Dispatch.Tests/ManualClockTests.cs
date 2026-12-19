namespace Tellurian.Trains.Dispatch.Tests;

// The clock stepped by hand, pushing to the time for dispatching.
[TestClass]
public sealed class ManualClockTests
{
    private static readonly TimeSpan DayStart = TimeSpan.FromHours(5);

    private DispatchTime _time = null!;
    private ManualClock _clock = null!;

    [TestInitialize]
    public void Setup()
    {
        _time = new DispatchTime();
        _clock = new ManualClock(_time);
        _clock.StartAt(DayStart);
    }

    [TestMethod]
    public void TheClock_StartsStoppedAtTheFirstSession() =>
        Assert.AreEqual(new ClockReading(ClockTime.InSession(1, new TimeSpan(5, 0, 0)), ClockState.Stopped), _time.Reading);

    [TestMethod]
    public void AfterARestart_TheClockStartsStopped_WhereDispatchingHadComeTo()
    {
        _clock.StartAt(DayStart, new OperatingTime(2, new TimeSpan(11, 50, 0)));

        Assert.AreEqual(new ClockReading(ClockTime.InSession(2, new TimeSpan(11, 50, 0)), ClockState.Stopped), _time.Reading);
    }

    [TestMethod]
    public void AfterARestart_InTheNight_TheClockIsOnTheDayAfter()
    {
        _clock.StartAt(DayStart, new OperatingTime(1, new TimeSpan(1, 30, 0)));

        Assert.AreEqual(ClockTime.InSession(2, new TimeSpan(1, 30, 0)), _time.Reading.Time, "01:30 of operating day 1 is in the night after it.");
    }

    [TestMethod]
    [DataRow(1, 5, 1)]
    [DataRow(1, 23, 1)]
    [DataRow(1, 1, 2)]
    [DataRow(2, 4, 3)]
    public void AMomentOfOperation_IsWhatTheClockShows_AndTheReverse(int operatingDay, int hour, int clockDay)
    {
        var moment = new OperatingTime(operatingDay, TimeSpan.FromHours(hour));

        Assert.AreEqual(ClockTime.InSession(clockDay, TimeSpan.FromHours(hour)), moment.ToClockTime(DayStart));
        Assert.AreEqual(moment, OperatingTime.FromClock(clockDay, TimeSpan.FromHours(hour), DayStart));
    }

    [TestMethod]
    public void ASteppedClock_PushesItsNewTime()
    {
        _clock.Step(TimeSpan.FromMinutes(10));
        _clock.Step(TimeSpan.FromMinutes(-1));

        Assert.AreEqual(ClockTime.InSession(1, new TimeSpan(5, 9, 0)), _time.Reading.Time);
    }

    [TestMethod]
    public void AtMidnight_TheSessionChanges()
    {
        _clock.Step(TimeSpan.FromHours(19));

        Assert.AreEqual(ClockTime.InSession(2, new TimeSpan(0, 0, 0)), _time.Reading.Time);
    }

    [TestMethod]
    public void TheClock_DoesNotGoBeforeTheFirstDay()
    {
        _clock.Step(TimeSpan.FromHours(-10));

        Assert.AreEqual(ClockTime.InSession(1, TimeSpan.Zero), _time.Reading.Time);
    }

    [TestMethod]
    public void TheNextSession_StartsTheNextDayAtTheDayStart()
    {
        _clock.NextSession();

        Assert.AreEqual(ClockTime.InSession(2, new TimeSpan(5, 0, 0)), _time.Reading.Time);
    }

    [TestMethod]
    public void AfterMidnight_TheNextSessionStartsTheSameDay()
    {
        _clock.Step(TimeSpan.FromHours(21));
        _clock.NextSession();

        Assert.AreEqual(ClockTime.InSession(2, new TimeSpan(5, 0, 0)), _time.Reading.Time);
    }

    [TestMethod]
    public void TheClock_IsStartedAndStopped()
    {
        _clock.StartOrStop();
        Assert.AreEqual(ClockState.Running, _time.Reading.State);

        _clock.StartOrStop();
        Assert.AreEqual(ClockState.Stopped, _time.Reading.State);
    }

    [TestMethod]
    public void AReset_GoesBackToTheFirstSession()
    {
        _clock.Step(TimeSpan.FromHours(30));
        _clock.StartOrStop();

        _clock.Reset();

        Assert.AreEqual(new ClockReading(ClockTime.InSession(1, new TimeSpan(5, 0, 0)), ClockState.Stopped), _time.Reading);
    }
}
