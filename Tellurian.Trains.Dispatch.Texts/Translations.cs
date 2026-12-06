using System.Collections;
using System.Globalization;
using System.Resources;
using Tellurian.Trains.Dispatch.Texts.Resources;

namespace Tellurian.Trains.Dispatch.Texts;

// The dispatcher GUI's texts in one language (Resources/GuiTexts.<language>.resx, British English in GuiTexts.resx).
public sealed class Translations
{
    private static readonly ResourceManager Resources = new(typeof(GuiTexts));

    private Translations(CultureInfo culture) => Culture = culture;

    public CultureInfo Culture { get; }

    public string Language => Culture.TwoLetterISOLanguageName;

    public string this[string key] => Resources.GetString(key, Culture) ?? key;

    // The texts of a page: in the station's language, or in the browser's when the station has none (GuiLanguages).
    public static Translations For(string? stationLanguage, IEnumerable<string> browserLanguages) =>
        new(GuiLanguages.Choose(stationLanguage, browserLanguages));

    public string Format(string key, params object?[] args) => string.Format(Culture, this[key], args);

    // Every text, by its key.
    public IReadOnlyDictionary<string, string> All() =>
        Resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!
            .Cast<DictionaryEntry>()
            .Select(entry => (string)entry.Key)
            .ToDictionary(key => key, key => this[key], StringComparer.Ordinal);
}
