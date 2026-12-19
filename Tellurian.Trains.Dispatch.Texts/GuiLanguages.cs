using System.Globalization;

namespace Tellurian.Trains.Dispatch.Texts;

// The languages the dispatcher GUI's texts are in, and which of them a page is shown in.
public static class GuiLanguages
{
    public const string Default = "en";

    // Each language's culture, for formatting and the right resources: British English is the neutral language.
    private static readonly Dictionary<string, string> CultureByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        [Default] = "en-GB",
        ["sv"] = "sv-SE",
        ["da"] = "da-DK",
        ["nb"] = "nb-NO",
        ["de"] = "de-DE",
    };

    public static bool Has(string? language) => language is not null && CultureByLanguage.ContainsKey(language);

    // The culture of the station's language, or, when the station has none the GUI has texts in, of the browser's
    // first language that it has (most preferred first); otherwise British English.
    public static CultureInfo Choose(string? stationLanguage, IEnumerable<string> browserLanguages)
    {
        ArgumentNullException.ThrowIfNull(browserLanguages);
        var culture = new[] { stationLanguage }.Concat(browserLanguages)
            .Select(CultureOf)
            .FirstOrDefault(c => c is not null);
        return CultureInfo.GetCultureInfo(culture ?? CultureByLanguage[Default]);
    }

    // The culture of a language such as sv or sv-FI; null when the GUI has no texts in it.
    private static string? CultureOf(string? language) =>
        string.IsNullOrWhiteSpace(language) ? null : CultureByLanguage.GetValueOrDefault(language.Split('-')[0].Trim());
}
