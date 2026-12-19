using System.Globalization;
using Tellurian.Trains.Dispatch.Layout;
using Tellurian.Trains.Dispatch.Positions;

namespace Tellurian.Trains.Dispatch.Server.Display;

// The part of the layout's map that is shown: the timetable stretches chosen, or the whole layout when none is.
internal sealed class ShownStretches
{
    private const char Separator = ',';

    private readonly LayoutMap _map;
    private readonly HashSet<int> _selected;
    private readonly Dictionary<int, LayoutMapPlace> _places;
    private readonly HashSet<(int, int)> _shownPairs;
    private readonly HashSet<(int, int)> _allPairs;

    public ShownStretches(LayoutMap map, string? query)
    {
        _map = map;
        _selected = [.. IdsFrom(query).Intersect(map.Stretches.Select(s => s.Id))];
        Tracks = IsWholeLayout ? map.Tracks : [.. map.Tracks.Where(t => t.StretchIds.Any(_selected.Contains))];
        var placeIds = Tracks.SelectMany(t => new[] { t.FromPlaceId, t.ToPlaceId }).ToHashSet();
        _places = map.Places.Where(p => placeIds.Contains(p.PlaceId)).ToDictionary(p => p.PlaceId);
        _shownPairs = [.. Tracks.Select(t => PairOf(t.FromPlaceId, t.ToPlaceId))];
        _allPairs = [.. map.Tracks.Select(t => PairOf(t.FromPlaceId, t.ToPlaceId))];
    }

    public bool IsWholeLayout => _selected.Count == 0;

    public IReadOnlyList<LayoutMapTrack> Tracks { get; }

    public IReadOnlyCollection<LayoutMapPlace> Places => _places.Values;

    public LayoutMapPlace? PlaceOf(int placeId) => _places.GetValueOrDefault(placeId);

    public bool IsSelected(LayoutMapStretch stretch) => _selected.Contains(stretch.Id);

    // The page address's value when the stretch is turned on or off; null for the whole layout.
    public string? ValueWhenToggled(LayoutMapStretch stretch)
    {
        var ids = _map.Stretches.Select(s => s.Id).Where(id => _selected.Contains(id) != (id == stretch.Id)).ToList();
        return ids.Count == 0 ? null : string.Join(Separator, ids);
    }

    // The colours to draw a track in: of the stretches shown that run over it.
    public IReadOnlyList<string> ColorsOf(LayoutMapTrack track) =>
        [.. _map.Stretches.Where(s => track.StretchIds.Contains(s.Id) && (IsWholeLayout || IsSelected(s))).Select(s => s.Color)];

    // True for a train at a place shown, or running over track shown; for every train with the whole layout.
    public bool Includes(TrainPosition position) => IsWholeLayout || position switch
    {
        TrainAtPlace at => _places.ContainsKey(at.Place.Id),
        TrainBetweenPlaces between => LegsOf(between).Any(IsShown),
    };

    // The places shown along a train's way between two places, in the order it runs.
    public IReadOnlyList<LayoutMapPlace> PlacesAlong(TrainBetweenPlaces between) =>
        [.. LegsOf(between)
            .Where(IsShown)
            .SelectMany(leg => new[] { leg.From.Id, leg.To.Id })
            .Distinct()
            .Select(id => _places[id])];

    // Between two places without track on the map, as when a train's way there is not known, both must be shown.
    private bool IsShown((OperationPlace From, OperationPlace To) leg) =>
        PairOf(leg.From.Id, leg.To.Id) is var pair && _allPairs.Contains(pair)
            ? _shownPairs.Contains(pair)
            : _places.ContainsKey(leg.From.Id) && _places.ContainsKey(leg.To.Id);

    private static IEnumerable<(OperationPlace From, OperationPlace To)> LegsOf(TrainBetweenPlaces between) =>
        between.Route.Zip(between.Route.Skip(1));

    private static (int, int) PairOf(int one, int other) => one < other ? (one, other) : (other, one);

    // The ids in a page address ("1,5"); anything that is not an id is left out.
    private static IEnumerable<int> IdsFrom(string? query) =>
        (query ?? string.Empty)
            .Split(Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null)
            .OfType<int>();
}
