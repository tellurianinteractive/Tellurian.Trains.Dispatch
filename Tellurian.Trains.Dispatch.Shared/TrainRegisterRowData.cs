namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>An entry in a station's train register, as the GUI shows it: each text as it is to be shown.</summary>
public sealed record TrainRegisterRowData
{
    /// <summary>Identifies the row: the entry's number in the register.</summary>
    public required int Sequence { get; init; }

    /// <summary>When it was done, as the clock showed it ("Dag 2: 12:40" or "12:40"); null when not known.</summary>
    public string? Time { get; init; }

    /// <summary>The train; null for an entry about a station.</summary>
    public string? Train { get; init; }

    /// <summary>What was done, in words ("Departed", "Passed Kyrkeby Ö", "Rise dispatched by phone").</summary>
    public required string Action { get; init; }

    /// <summary>Where the train runs in the section, from and to ("Gårdsjö – Rotebro"); null for an entry about a station.</summary>
    public string? Between { get; init; }

    /// <summary>The station whose dispatcher did it.</summary>
    public string? By { get; init; }

    /// <summary>How the train kept its time when it departed or arrived; null for other entries.</summary>
    public PunctualityData? Punctuality { get; init; }

    /// <summary>Small texts under what was done.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];
}
