namespace Tellurian.Trains.Dispatch.Tests;

// The time for dispatching: what the clock pushes through ITime, read through IClock.
[TestClass]
public sealed class DispatchTimeTests
{
    [TestMethod]
    public void BeforeAnything_IsPushed_TheTimeIsNotKnownAndTheClockNotStarted() =>
        Assert.AreEqual(ClockReading.None, ((IClock)new DispatchTime()).Reading);

    [TestMethod]
    public void APushedTimeAndState_AreTheReading()
    {
        var time = new DispatchTime();

        time.Changed(new TimeSpan(2, 7, 43, 0));
        time.StateChanged(ClockState.Running);

        Assert.AreEqual(new ClockReading(new TimeSpan(2, 7, 43, 0), ClockState.Running), time.Reading);
        Assert.IsTrue(time.Reading.IsRunning);
    }

    [TestMethod]
    public void AStoppedClock_KeepsItsTime()
    {
        var time = new DispatchTime();
        time.Changed(TimeSpan.FromHours(8));
        time.StateChanged(ClockState.Running);

        time.StateChanged(ClockState.Stopped);

        Assert.AreEqual(new ClockReading(TimeSpan.FromHours(8), ClockState.Stopped), time.Reading);
        Assert.IsFalse(time.Reading.IsRunning);
    }

    [TestMethod]
    public void AnUnknownTime_ReplacesThePushedOne()
    {
        var time = new DispatchTime();
        time.Changed(TimeSpan.FromHours(8));

        time.Unknown();

        Assert.IsNull(time.Reading.Time);
    }

    [TestMethod]
    public void ARunningClockWhoseTimeIsUnknown_IsNotRunning()
    {
        var time = new DispatchTime();
        time.Changed(TimeSpan.FromHours(8));
        time.StateChanged(ClockState.Running);

        time.Unknown();

        Assert.AreEqual(ClockState.Running, time.Reading.State);
        Assert.IsFalse(time.Reading.IsRunning);
    }

    [TestMethod]
    public void OnlyANewTimeOrState_IsAChange()
    {
        var time = new DispatchTime();
        var changes = new List<ClockReading>();
        time.ReadingChanged += changes.Add;

        time.Changed(TimeSpan.FromHours(8));
        time.Changed(TimeSpan.FromHours(8));
        time.StateChanged(ClockState.Running);
        time.StateChanged(ClockState.Running);
        time.Unknown();

        Assert.HasCount(3, changes);
        Assert.AreEqual(new ClockReading(null, ClockState.Running), changes[^1]);
    }
}
