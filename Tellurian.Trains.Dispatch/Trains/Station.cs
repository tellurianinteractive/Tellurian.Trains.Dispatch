using Tellurian.Trains.Dispatch.Layout;

namespace Tellurian.Trains.Dispatch.Trains;

/// <summary>
/// A station is a manned or unmanned place where trains can stop,
/// passengers can board/alight, and dispatching operations are performed.
/// </summary>
/// <param name="Name">Full name of the station (e.g., "Stockholm Central").</param>
/// <param name="Signature">Short code (e.g., "Cst").</param>
/// <param name="IsManned">True if the station has a dispatcher on duty.</param>
public record Station(string Name, string Signature)
    : OperationPlace(Name, Signature)
{
    /// <summary>
    /// The dispatcher responsible for this station.
    /// Set during Broker initialization.
    /// </summary>
    public IDispatcher Dispatcher { get; internal set; } = default!;
    public bool IsManned { get; init; } = true;

    /// <summary>
    /// True when the station's dispatcher has no tablet or computer and dispatches by phone: the dispatcher at the
    /// other end of each line does the station's part (see <see cref="TrainSection.PhoneStation"/>). Set for the
    /// session, as the meeting is equipped, by <see cref="Brokers.IBroker.SetDispatchedByPhoneAsync"/>.
    /// </summary>
    public bool IsDispatchedByPhone { get; set; }

    /// <summary>
    /// True when this is not a place on the layout but the desk of a train controller, who works a line of unmanned
    /// locations by phone (<see cref="Layout.OperationPlace.IsWorkedByTrainController"/>): a dispatcher of its own,
    /// with no tracks. A train controller who sits at a station works from that station's dispatcher instead.
    /// </summary>
    public bool IsTrainController { get; init; }
    public override bool IsControlled => true;

    /// <summary>
    /// The preferred language for the dispatcher at this station.
    /// Uses culture codes: en-GB, de, nb, sv, da.
    /// If null, falls back to the application's default language (en-GB).
    /// </summary>
    public string? PreferredLanguage { get; init; }

    /// <summary>
    /// Override to prevent circular reference with StationDispatcher in hash code calculation.
    /// Uses base implementation which hashes by Id only.
    /// </summary>
    public override int GetHashCode() => base.GetHashCode();
}

