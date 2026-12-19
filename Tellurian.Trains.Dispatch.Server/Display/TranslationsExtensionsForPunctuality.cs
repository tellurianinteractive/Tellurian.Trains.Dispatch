using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

// How trains keep their time is told with the same signs everywhere: + is ahead of schedule, − behind it, and ± on time.
internal static class TranslationsExtensionsForPunctuality
{
    extension(Translations texts)
    {
        // minutesLate: negative when the train is early; null when it is not known.
        public PunctualityData? Punctuality(int? minutesLate) => minutesLate switch
        {
            null => null,
            > 0 => new(texts.Format("MinutesBehind", minutesLate), "behind"),
            < 0 => new(texts.Format("MinutesAhead", -minutesLate), "ahead"),
            _ => new(texts["OnTime"], "ontime"),
        };

        public string PunctualityInWords(int minutesLate) => minutesLate switch
        {
            > 0 => texts.Format("MinutesBehindInWords", minutesLate),
            < 0 => texts.Format("MinutesAheadInWords", -minutesLate),
            _ => texts["OnTimeInWords"],
        };
    }
}
