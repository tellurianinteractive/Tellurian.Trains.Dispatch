using CsvHelper;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Data.Csv;

/// <summary>
/// The kind of an entry in the train register CSV file.
/// </summary>
public enum TrainRegisterEntryKind
{
    /// <summary>An action done on a train section (<see cref="TrainActionEntry"/>).</summary>
    Action,
    /// <summary>A station set to be dispatched by phone, or with its tablet again (<see cref="DispatchedByPhoneEntry"/>).</summary>
    DispatchedByPhone,
    /// <summary>A train given another track (<see cref="TrackChangedEntry"/>).</summary>
    TrackChanged,
    /// <summary>A dispatcher proposed that trains depart without a request on a line (<see cref="LineAgreementEntry"/>).</summary>
    WithoutRequestProposed,
    /// <summary>A dispatcher accepted it.</summary>
    WithoutRequestAccepted,
    /// <summary>A dispatcher rejected it.</summary>
    WithoutRequestRejected,
    /// <summary>A dispatcher revoked it.</summary>
    WithoutRequestRevoked
}

/// <summary>
/// An entry of the train register as a row of its CSV file.
/// </summary>
/// <remarks>
/// CSV format:
/// Sequence,RecordedAt,OperatingDay,TimeOfDay,Kind,SectionId,Action,DispatcherId,PassedPlaceId,StationId,IsDispatchedByPhone,Track,IsAtDeparture
/// OperatingDay and TimeOfDay are empty when the clock's time was not known.
/// </remarks>
[CsvRecord]
public partial class CsvTrainRegisterRecord
{
    /// <summary>The entry's number in the register, from 1.</summary>
    public int Sequence { get; set; }

    /// <summary>The real time the entry was made.</summary>
    public DateTimeOffset RecordedAt { get; set; }

    /// <summary>The operating day it was done on; empty when the clock's time was not known.</summary>
    public int? OperatingDay { get; set; }

    /// <summary>The fast clock time of day it was done at; empty when the clock's time was not known.</summary>
    public TimeSpan? TimeOfDay { get; set; }

    /// <summary>The kind of entry.</summary>
    public TrainRegisterEntryKind Kind { get; set; }

    /// <summary>The train section the action was done on (for an Action).</summary>
    public int? SectionId { get; set; }

    /// <summary>The action (for an Action).</summary>
    public DispatchAction? Action { get; set; }

    /// <summary>The dispatcher the action was done as; empty for DispatchedByPhone.</summary>
    public int? DispatcherId { get; set; }

    /// <summary>The signal-controlled place passed (for an Action that is a Pass).</summary>
    public int? PassedPlaceId { get; set; }

    /// <summary>The station (for DispatchedByPhone), or the one at the other end of the line (for WithoutRequest...).</summary>
    public int? StationId { get; set; }

    /// <summary>True when set to be dispatched by phone, false when with its tablet again (for DispatchedByPhone).</summary>
    public bool? IsDispatchedByPhone { get; set; }

    /// <summary>The number of the new track (for TrackChanged).</summary>
    public string? Track { get; set; }

    /// <summary>True where the train starts its run, false where it arrives (for TrackChanged).</summary>
    public bool? IsAtDeparture { get; set; }

    /// <summary>
    /// Creates the row of an entry.
    /// </summary>
    public static CsvTrainRegisterRecord From(TrainRegisterEntry entry)
    {
        var record = new CsvTrainRegisterRecord
        {
            Sequence = entry.Sequence,
            RecordedAt = entry.RecordedAt,
            OperatingDay = entry.At?.OperatingDay,
            TimeOfDay = entry.At?.TimeOfDay,
        };
        return entry switch
        {
            TrainActionEntry done => record.WithAction(done),
            DispatchedByPhoneEntry byPhone => record.WithDispatchedByPhone(byPhone),
            TrackChangedEntry changed => record.WithTrackChanged(changed),
            LineAgreementEntry agreement => record.WithLineAgreement(agreement),
        };
    }

    /// <summary>
    /// The entry of the row; null when the row is not complete.
    /// </summary>
    public TrainRegisterEntry? ToEntry()
    {
        var at = OperatingDay is { } day && TimeOfDay is { } time ? new OperatingTime(day, time) : null;
        return Kind switch
        {
            TrainRegisterEntryKind.Action when SectionId is { } sectionId && Action is { } action && DispatcherId is { } dispatcherId => new TrainActionEntry
            {
                Sequence = Sequence,
                RecordedAt = RecordedAt,
                At = at,
                SectionId = sectionId,
                Action = action,
                DispatcherId = dispatcherId,
                PassedPlaceId = PassedPlaceId,
            },
            TrainRegisterEntryKind.DispatchedByPhone when StationId is { } stationId && IsDispatchedByPhone is { } isDispatchedByPhone => new DispatchedByPhoneEntry
            {
                Sequence = Sequence,
                RecordedAt = RecordedAt,
                At = at,
                StationId = stationId,
                IsDispatchedByPhone = isDispatchedByPhone,
            },
            TrainRegisterEntryKind.TrackChanged when SectionId is { } changedId && Track is { Length: > 0 } track && DispatcherId is { } by => new TrackChangedEntry
            {
                Sequence = Sequence,
                RecordedAt = RecordedAt,
                At = at,
                SectionId = changedId,
                IsAtDeparture = IsAtDeparture == true,
                Track = track,
                DispatcherId = by,
            },
            _ when AgreementActionOf(Kind) is { } agreementAction && DispatcherId is { } agreeing && StationId is { } neighbourId => new LineAgreementEntry
            {
                Sequence = Sequence,
                RecordedAt = RecordedAt,
                At = at,
                DispatcherId = agreeing,
                NeighbourId = neighbourId,
                Action = agreementAction,
            },
            _ => null,
        };
    }

    private static LineAgreementAction? AgreementActionOf(TrainRegisterEntryKind kind) => kind switch
    {
        TrainRegisterEntryKind.WithoutRequestProposed => LineAgreementAction.Propose,
        TrainRegisterEntryKind.WithoutRequestAccepted => LineAgreementAction.Accept,
        TrainRegisterEntryKind.WithoutRequestRejected => LineAgreementAction.Reject,
        TrainRegisterEntryKind.WithoutRequestRevoked => LineAgreementAction.Revoke,
        _ => null,
    };

    private CsvTrainRegisterRecord WithLineAgreement(LineAgreementEntry agreement)
    {
        Kind = agreement.Action switch
        {
            LineAgreementAction.Propose => TrainRegisterEntryKind.WithoutRequestProposed,
            LineAgreementAction.Accept => TrainRegisterEntryKind.WithoutRequestAccepted,
            LineAgreementAction.Reject => TrainRegisterEntryKind.WithoutRequestRejected,
            LineAgreementAction.Revoke => TrainRegisterEntryKind.WithoutRequestRevoked,
            _ => throw new ArgumentOutOfRangeException(nameof(agreement), agreement.Action, null),
        };
        DispatcherId = agreement.DispatcherId;
        StationId = agreement.NeighbourId;
        return this;
    }

    private CsvTrainRegisterRecord WithAction(TrainActionEntry done)
    {
        Kind = TrainRegisterEntryKind.Action;
        SectionId = done.SectionId;
        Action = done.Action;
        DispatcherId = done.DispatcherId;
        PassedPlaceId = done.PassedPlaceId;
        return this;
    }

    private CsvTrainRegisterRecord WithTrackChanged(TrackChangedEntry changed)
    {
        Kind = TrainRegisterEntryKind.TrackChanged;
        SectionId = changed.SectionId;
        IsAtDeparture = changed.IsAtDeparture;
        Track = changed.Track;
        DispatcherId = changed.DispatcherId;
        return this;
    }

    private CsvTrainRegisterRecord WithDispatchedByPhone(DispatchedByPhoneEntry byPhone)
    {
        Kind = TrainRegisterEntryKind.DispatchedByPhone;
        StationId = byPhone.StationId;
        IsDispatchedByPhone = byPhone.IsDispatchedByPhone;
        return this;
    }
}
