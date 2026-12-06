using System.Globalization;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;
using FastclockState = Tellurian.Trains.MeetingApp.Contracts.Events.ClockState;

namespace Tellurian.Trains.Dispatch.Server.Services;

// Pushes what the Fastclock tells on its event stream to the time for dispatching: the game time, with the clock's
// session or weekday (a game time has one or none), and the clock's state. Only game time is pushed: real time, which
// a realtime clock or a paused clock shows, is never the time for dispatching.
public sealed class FastclockEventPusher(ITime time)
{
    public void Push(ClockEvent clockEvent)
    {
        switch (clockEvent)
        {
            case ClockStateEvent state:
                time.StateChanged(state.State.ToDispatch());
                break;
            case ClockTimeEvent { Kind: TimeKind.Game } game:
                if (game.Time.ToClockTime() is { } clockTime) time.Changed(clockTime);
                break;
            case ClockTimeEvent:
            case ClockConnectedEvent:
            case ClockConfigurationEvent:
            case ClockMessageEvent:
            case ClockHeartbeatEvent:
                break;
        }
    }
}

public static class FastclockTimeExtensions
{
    private const string TimeOfDayFormat = @"hh\:mm";

    extension(GameTime gameTime)
    {
        // The game time as dispatching takes it, or null when it cannot be read.
        public ClockTime? ToClockTime()
        {
            if (!TimeSpan.TryParseExact(gameTime.Time, TimeOfDayFormat, CultureInfo.InvariantCulture, out var timeOfDay)) return null;
            if (gameTime.Session >= 1) return ClockTime.InSession(gameTime.Session, timeOfDay);
            return gameTime.Weekday.ToDayOfWeek() is { } weekday ? ClockTime.OnWeekday(weekday, timeOfDay) : ClockTime.WithoutDay(timeOfDay);
        }
    }

    extension(Weekday weekday)
    {
        public DayOfWeek? ToDayOfWeek() => weekday switch
        {
            Weekday.Monday => DayOfWeek.Monday,
            Weekday.Tuesday => DayOfWeek.Tuesday,
            Weekday.Wednesday => DayOfWeek.Wednesday,
            Weekday.Thursday => DayOfWeek.Thursday,
            Weekday.Friday => DayOfWeek.Friday,
            Weekday.Saturday => DayOfWeek.Saturday,
            Weekday.Sunday => DayOfWeek.Sunday,
            _ => null,
        };
    }

    extension(FastclockState state)
    {
        public ClockState ToDispatch() => state switch
        {
            FastclockState.NotStarted => ClockState.NotStarted,
            FastclockState.Running => ClockState.Running,
            FastclockState.Stopped => ClockState.Stopped,
            FastclockState.Paused => ClockState.Paused,
            FastclockState.Break => ClockState.Break,
            FastclockState.Completed => ClockState.Completed,
            _ => ClockState.Stopped,
        };
    }
}
