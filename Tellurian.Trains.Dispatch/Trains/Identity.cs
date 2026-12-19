namespace Tellurian.Trains.Dispatch.Trains;

public record Identity(string Prefix, int Number)
{
    /// <summary>
    /// The whole identity as the timetable writes it, with any suffix of the train's category; the prefix and the number
    /// when nothing else is given.
    /// </summary>
    public string FullText { get => field ?? ToString().Trim(); init; }

    public override string ToString() => $"{Prefix} {Number}";
};

