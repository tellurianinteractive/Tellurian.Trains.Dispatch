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
            /// A scheduled time of a train on an operating day, placed in the whole period: within its day, which starts
            /// at <paramref name="dayStart"/>, after the days before it. Scheduled times of later days are
            /// <c>(day - 1)</c> days later than on the first day, also when they are after midnight.
            /// </summary>
            /// <param name="operatingDay">The train's operating day, starting with 1.</param>
            /// <param name="dayStart">The fast clock time each operating day starts at.</param>
            public TimeSpan InPeriod(int operatingDay, TimeSpan dayStart)
            {
                var daysBefore = TimeSpan.FromDays(Math.Max(0, operatingDay - 1));
                return (time - daysBefore).InOperatingDayStartingAt(dayStart) + daysBefore;
            }
        }

        extension<T>(IList<T>? list)
        {
            public IList<T>? Reversed => list is null ? null : [.. list.Reverse()];
        }
    }
}
