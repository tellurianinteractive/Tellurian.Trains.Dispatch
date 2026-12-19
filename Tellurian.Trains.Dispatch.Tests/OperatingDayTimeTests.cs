using Tellurian.Trains.Dispatch.Utilities;

namespace Tellurian.Trains.Dispatch.Tests;

[TestClass]
public sealed class OperatingDayTimeTests
{
    private static readonly TimeSpan DayStart = TimeSpan.FromHours(5);

    [TestMethod]
    public void TimeAfterDayStart_IsUnchanged() =>
        Assert.AreEqual(TimeSpan.FromHours(23.5), TimeSpan.FromHours(23.5).InOperatingDayStartingAt(DayStart));

    [TestMethod]
    public void DayStart_IsUnchanged() =>
        Assert.AreEqual(DayStart, DayStart.InOperatingDayStartingAt(DayStart));

    [TestMethod]
    public void TimeBeforeDayStart_IsAfterMidnight() =>
        Assert.AreEqual(TimeSpan.FromHours(24.5), TimeSpan.FromHours(0.5).InOperatingDayStartingAt(DayStart));

    [TestMethod]
    public void TimeOnNextDay_IsUnchanged() =>
        Assert.AreEqual(TimeSpan.FromHours(24.5), TimeSpan.FromHours(24.5).InOperatingDayStartingAt(DayStart));

    [TestMethod]
    public void DefaultDayStart_KeepsCalendarDay() =>
        Assert.AreEqual(TimeSpan.FromHours(0.5), TimeSpan.FromHours(0.5).InOperatingDayStartingAt(TimeSpan.Zero));

    [TestMethod]
    public void ScheduledTimeOnTheFirstDay_IsInItsOperatingDay() =>
        Assert.AreEqual(TimeSpan.FromHours(24.5), TimeSpan.FromHours(0.5).InPeriod(operatingDay: 1, DayStart));

    [TestMethod]
    public void ScheduledTimeOnALaterDay_FollowsTheDaysBefore() =>
        Assert.AreEqual(TimeSpan.FromHours(24 + 5.25), TimeSpan.FromHours(24 + 5.25).InPeriod(operatingDay: 2, DayStart));

    [TestMethod]
    public void ScheduledTimeBeforeTheDayStartOnALaterDay_IsInTheNightBeforeThatDay()
    {
        var scheduled = TimeSpan.FromHours(24.5).InPeriod(operatingDay: 2, DayStart);

        Assert.AreEqual(TimeSpan.FromHours(24.5), scheduled);
        Assert.AreEqual(OperatingTime.FromClock(clockDay: 2, TimeSpan.FromHours(0.5), DayStart).InPeriod(DayStart), scheduled, "When the clock shows day 2 at 00:30.");
    }

    [TestMethod]
    public void ScheduledTimeAfterMidnightOfATrainThatStartedTheDayBefore_IsInTheSameNight() =>
        Assert.AreEqual(TimeSpan.FromHours(48.5), TimeSpan.FromHours(48.5).InPeriod(operatingDay: 2, DayStart));

    [TestMethod]
    public void ClockAfterMidnight_IsInTheNightOfThePreviousOperatingDay()
    {
        var now = OperatingTime.FromClock(clockDay: 2, TimeSpan.FromHours(2), DayStart);

        Assert.AreEqual(new OperatingTime(1, TimeSpan.FromHours(2)), now);
        Assert.AreEqual(TimeSpan.FromHours(26), now.InPeriod(DayStart));
    }

    [TestMethod]
    public void ClockAfterDayStart_IsOnItsOwnDay() =>
        Assert.AreEqual(TimeSpan.FromHours(24 + 6), OperatingTime.FromClock(clockDay: 2, TimeSpan.FromHours(6), DayStart).InPeriod(DayStart));

    [TestMethod]
    public void ClockBeforeTheFirstDayStarts_IsBeforeEveryTrain() =>
        Assert.AreEqual(TimeSpan.FromHours(3), OperatingTime.FromClock(clockDay: 1, TimeSpan.FromHours(3), DayStart).InPeriod(DayStart));

    [TestMethod]
    public void AroundTheClock_TimeOnlyMovesForward()
    {
        // 24-hour operation: the clock passes midnight and then the day start, and the moment keeps increasing.
        var beforeMidnight = OperatingTime.FromClock(1, TimeSpan.FromHours(23.5), DayStart).InPeriod(DayStart);
        var afterMidnight = OperatingTime.FromClock(2, TimeSpan.FromHours(0.5), DayStart).InPeriod(DayStart);
        var afterDayStart = OperatingTime.FromClock(2, TimeSpan.FromHours(5.5), DayStart).InPeriod(DayStart);

        Assert.IsLessThan(afterMidnight, beforeMidnight);
        Assert.IsLessThan(afterDayStart, afterMidnight);
    }
}
