namespace Tellurian.Trains.Dispatch.Utilities
{
    public static class UtilityExtensions
    {

        private static int _nextId;

        extension(int id)
        {
            internal int OrNextId => id <= 0 ? Interlocked.Increment(ref _nextId) : id;
        }

        extension(TimeSpan time)
        {
            /// <summary>
            /// The time within an operating day that starts at <paramref name="dayStart"/>:
            /// a time of day before the start belongs to the end of the operating day, after midnight.
            /// </summary>
            /// <param name="dayStart">The fast clock time the operating day starts at.</param>
            public TimeSpan InOperatingDayStartingAt(TimeSpan dayStart) =>
                time < dayStart ? time + TimeSpan.FromDays(1) : time;

            /// <summary>
            /// A scheduled time of a train on an operating day, placed in the whole period, which begins on the first day at
            /// <paramref name="dayStart"/> and goes on around the clock. Scheduled times of later days are <c>(day - 1)</c>
            /// days later than on the first day; one before <paramref name="dayStart"/> is in the night before that day,
            /// after the trains of the day before. Nothing runs before the first day starts, so there such a time is after
            /// midnight.
            /// </summary>
            /// <param name="operatingDay">The train's operating day, starting with 1.</param>
            /// <param name="dayStart">The fast clock time the first operating day starts at.</param>
            public TimeSpan InPeriod(int operatingDay, TimeSpan dayStart) =>
                operatingDay > 1 ? time : time.InOperatingDayStartingAt(dayStart);
        }

        extension<T>(IList<T>? list)
        {
            public IList<T>? Reversed => list is null ? null : [.. list.Reverse()];
        }
    }
}
