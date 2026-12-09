namespace Tellurian.Trains.Dispatch.Register;

/// <summary>
/// An entry in the train register: something a dispatcher did, when, in the order it was done. The register is the
/// record of dispatching: replaying its entries in order on a restart brings back the state of every train and section
/// (see <see cref="Brokers.ITrainRegisterProvider"/>).
/// </summary>
public closed record TrainRegisterEntry
{
    /// <summary>The entry's number in the register, from 1, in the order the entries were made.</summary>
    public required int Sequence { get; init; }

    /// <summary>The real time the entry was made.</summary>
    public required DateTimeOffset RecordedAt { get; init; }

    /// <summary>The operating day and fast clock time it was done at; null when the clock's time was not known.</summary>
    public OperatingTime? At { get; init; }
}
