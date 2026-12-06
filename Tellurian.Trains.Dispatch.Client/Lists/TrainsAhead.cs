namespace Tellurian.Trains.Dispatch.Client.Lists;

// How many trains ahead each list of a station shows, besides the delayed ones: chosen on the station page, kept in the
// page address (?trains=20), and passed to the API as max, with the view as per.
public static class TrainsAhead
{
    public const string QueryName = "trains";
    public const string All = "all";
    public const string Default = "10";

    public static IReadOnlyList<string> Choices { get; } = [Default, "20", "30", All];

    // The choice in the page address; the default when there is none, or it is not one of the choices.
    public static string FromQueryValue(string? value) =>
        Choices.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? Default;

    // The choice in the page address; null for the default, which needs none.
    public static string? QueryValueOf(string choice) => choice == Default ? null : choice;
}
