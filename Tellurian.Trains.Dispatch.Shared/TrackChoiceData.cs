namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>A track a train can have at a station. HATEOAS link: a client follows the href to give the train the track.</summary>
/// <param name="Track">The track's number or name, such as "2" or "4a".</param>
/// <param name="Href">Where to post to give the train this track.</param>
/// <param name="IsSelected">True for the track the train has now.</param>
public sealed record TrackChoiceData(string Track, string Href, bool IsSelected)
{
    /// <summary>
    /// True when the layout drawing shows that the train can't get between this track and the line it arrives or departs by.
    /// The track can be given all the same: it is for the dispatcher to be warned. False also when the drawing doesn't tell.
    /// </summary>
    public bool IsUnreachable { get; init; }
}
