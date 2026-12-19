namespace Tellurian.Trains.Dispatch.Diagrams;

public static class DelayExtensions
{
    private const int MinutesPerHour = 60;

    extension(int minutes)
    {
        public bool IsAnHourOrMore => minutes >= MinutesPerHour;

        // For minutes that are not negative: "59", but "1:00" from an hour.
        public string AsMinutesOrHours =>
            minutes.IsAnHourOrMore ? $"{minutes / MinutesPerHour}:{minutes % MinutesPerHour:00}" : $"{minutes}";
    }
}
