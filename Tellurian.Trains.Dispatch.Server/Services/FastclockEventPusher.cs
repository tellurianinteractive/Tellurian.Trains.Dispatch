using System.Globalization;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using FastclockState = Tellurian.Trains.MeetingApp.Contracts.Events.ClockState;

namespace Tellurian.Trains.Dispatch.Server.Services;

// Pushes what the Fastclock tells on its event stream to the time for dispatching: the game time, with the session as
// the days (0 when the clock has no weekdays), and the clock's state. One instance per connection, since every
// connection starts with a full snapshot.
public sealed class FastclockEventPusher(ITime time)
{
    private const string TimeOfDayFormat = @"hh\:mm";

    private bool _isRealtime;

    public void Push(ClockEvent clockEvent)
    {
        switch (clockEvent)
        {
            case ClockConfigurationEvent configuration:
                _isRealtime = configuration.IsRealtime;
                break;
            case ClockStateEvent state:
                time.StateChanged(state.State.ToDispatch());
                break;
            case ClockTimeEvent { Kind: TimeKind.Game } game:
                PushTime(game.Time);
                break;
            case ClockTimeEvent { Kind: TimeKind.Real } real:
                // Real time is the time only for a realtime clock; otherwise it is shown while the game is paused,
                // and the game time stands still.
                if (_isRealtime) PushTime(real.Time with { Session = 0 });
                break;
            case ClockTimeEvent:
            case ClockConnectedEvent:
            case ClockMessageEvent:
            case ClockHeartbeatEvent:
                break;
        }
    }

    private void PushTime(GameTime gameTime)
    {
        if (gameTime.Session < 0) return;
        if (!TimeSpan.TryParseExact(gameTime.Time, TimeOfDayFormat, CultureInfo.InvariantCulture, out var timeOfDay)) return;
        time.Changed(TimeSpan.FromDays(gameTime.Session) + timeOfDay);
    }
}

public static class FastclockStateExtensions
{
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
