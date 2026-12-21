namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// A station's page as the dispatcher GUI shows it, laid out and worded by the server in the station's language: the
/// GUI shows the texts as given and decides nothing from the state of trains; icons and styling are the GUI's own.
/// </summary>
public sealed record StationDisplayData
{
    /// <summary>The dispatcher's id.</summary>
    public required int Id { get; init; }

    /// <summary>The station's signature.</summary>
    public required string Signature { get; init; }

    /// <summary>The station's name.</summary>
    public required string StationName { get; init; }

    /// <summary>The language the texts are in, the station's preferred language; null when it has none.</summary>
    public string? PreferredLanguage { get; init; }

    /// <summary>The href of the server-sent events that tell when the page is to be reloaded.</summary>
    public required string Events { get; init; }

    /// <summary>The href of the station's train register, as the GUI shows it (<see cref="TrainRegisterDisplayData"/>).</summary>
    public required string Register { get; init; }

    /// <summary>The clock, or null while its time is not known.</summary>
    public ClockDisplayData? Clock { get; init; }

    /// <summary>A problem to show above the lists, or null when there is none.</summary>
    public MessageData? Problem { get; init; }

    /// <summary>A notice to show above the lists, such as that the station is dispatched by phone; or null.</summary>
    public MessageData? Notice { get; init; }

    /// <summary>
    /// The lines where trains can depart without a request, if the dispatchers at both ends agree; to show above the lists.
    /// Empty when there are none, or when the server is not set to allow it.
    /// </summary>
    public IReadOnlyList<LineAgreementDisplayData> LineAgreements { get; init; } = [];

    /// <summary>The orders the lists can be shown in, from the station's sides; empty when there is nothing to choose.</summary>
    public IReadOnlyList<ChoiceData> PaneOrders { get; init; } = [];

    /// <summary>The lists, from left to right.</summary>
    public required IReadOnlyList<TrainListDisplayData> Lists { get; init; }
}
