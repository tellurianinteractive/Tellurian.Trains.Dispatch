using Tellurian.Trains.Dispatch.Diagrams;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

// How trains keep their time is told with the same signs everywhere: + is ahead of schedule, − behind it, and ± on time.
// Less than an hour is told in minutes (59 min), and from an hour in hours and minutes (1:00).
internal static class TranslationsExtensionsForPunctuality
{
    extension(Translations texts)
    {
        // minutesLate: negative when the train is early; null when it is not known.
        public PunctualityData? Punctuality(int? minutesLate) => minutesLate switch
        {
            null => null,
            > 0 and var late => new(texts.TimeOf(late, "MinutesBehind", "HoursBehind"), "behind"),
            < 0 and var late => new(texts.TimeOf(-late, "MinutesAhead", "HoursAhead"), "ahead"),
            _ => new(texts["OnTime"], "ontime"),
        };

        public string PunctualityInWords(int minutesLate) => minutesLate switch
        {
            > 0 => texts.TimeOf(minutesLate, "MinutesBehindInWords", "HoursBehindInWords"),
            < 0 => texts.TimeOf(-minutesLate, "MinutesAheadInWords", "HoursAheadInWords"),
            _ => texts["OnTimeInWords"],
        };

        private string TimeOf(int minutes, string minutesKey, string hoursKey) =>
            texts.Format(minutes.IsAnHourOrMore ? hoursKey : minutesKey, minutes.AsMinutesOrHours);
    }
}
