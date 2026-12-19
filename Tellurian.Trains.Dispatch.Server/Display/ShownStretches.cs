using System.Globalization;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Models.Timetables;

namespace Tellurian.Trains.Dispatch.Server.Display;

// The part of the layout that is shown: the timetable stretches chosen, or the whole layout when none is.
internal sealed class ShownStretches
{
    private const char Separator = ',';

    private readonly LayoutMap _map;
    private readonly HashSet<int> _selected;

    public ShownStretches(LayoutMap map, string? query)
    {
        _map = map;
        _selected = [.. IdsFrom(query).Intersect(map.Stretches.Select(s => s.Id))];
        Topology = IsWholeLayout ? map.Topology : PartOf(map.Topology);
    }

    public bool IsWholeLayout => _selected.Count == 0;

    public LayoutTopology Topology { get; }

    public LayoutTopology WholeTopology => _map.Topology;

    public bool IsSelected(LayoutMapStretch stretch) => _selected.Contains(stretch.Id);

    // The page address's value when the stretch is turned on or off; null for the whole layout.
    public string? ValueWhenToggled(LayoutMapStretch stretch)
    {
        var ids = _map.Stretches.Select(s => s.Id).Where(id => _selected.Contains(id) != (id == stretch.Id)).ToList();
        return ids.Count == 0 ? null : string.Join(Separator, ids);
    }

    private LayoutTopology PartOf(LayoutTopology whole)
    {
        var lines = whole.Lines.Where(line => line.TimetableStretchIds.Any(_selected.Contains)).ToList();
        var places = lines.SelectMany(line => new[] { line.FromLocationId, line.ToLocationId }).ToHashSet();
        return new([.. whole.Places.Where(place => places.Contains(place.LocationId))], lines);
    }

    // The ids in a page address ("1,5"); anything that is not an id is left out.
    private static IEnumerable<int> IdsFrom(string? query) =>
        (query ?? string.Empty)
            .Split(Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null)
            .OfType<int>();
}
