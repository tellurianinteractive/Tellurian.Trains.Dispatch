using CsvHelper;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Register;

namespace Tellurian.Trains.Dispatch.Data.Csv;

/// <summary>
/// Keeps the train register in a CSV file, one row per entry, appended as dispatching goes on. Each entry is written
/// through to the disk before <see cref="RecordAsync"/> returns, so it can be replayed also after a power cut.
/// </summary>
/// <param name="directoryPath">Directory where the CSV file is kept.</param>
public sealed class CsvTrainRegisterProvider(string directoryPath) : ITrainRegisterProvider, IDisposable
{
    private const string FileName = "train-register.csv";
    private const string HeaderEndBeforeTrackChanges = ",IsDispatchedByPhone";
    private const string TrackChangeColumns = ",Track,IsAtDeparture";

    private readonly string _filePath = Path.Combine(directoryPath, FileName);
    private readonly Lock _writeLock = new();
    private FileStream? _stream;
    private StreamWriter? _streamWriter;
    private CsvWriter? _csvWriter;

    /// <inheritdoc />
    public bool HasEntries => File.Exists(_filePath) && new FileInfo(_filePath).Length > 0;

    /// <inheritdoc />
    public Task RecordAsync(TrainRegisterEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_writeLock)
        {
            var csvWriter = EnsureWriterOpen();
            csvWriter.WriteRecord(CsvTrainRegisterRecord.From(entry));
            csvWriter.Flush();
            _streamWriter!.Flush();
            _stream!.Flush(flushToDisk: true);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TrainRegisterEntry>> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_filePath)) return [];
        lock (_writeLock)
        {
            AddMissingColumns();
        }
        using var reader = new StreamReader(new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        await using var csv = CsvReader.Create(reader, CsvReaderOptions.Default);
        var entries = new List<TrainRegisterEntry>();
        await foreach (var record in csv.GetRecordsAsync<CsvTrainRegisterRecord>(cancellationToken).ConfigureAwait(false))
        {
            if (record.ToEntry() is { } entry) entries.Add(entry);
        }
        return [.. entries.OrderBy(e => e.Sequence)];
    }

    /// <inheritdoc />
    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        lock (_writeLock)
        {
            CloseWriter();
            if (File.Exists(_filePath)) File.Delete(_filePath);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_writeLock)
        {
            CloseWriter();
        }
    }

    private CsvWriter EnsureWriterOpen()
    {
        if (_csvWriter is not null) return _csvWriter;
        Directory.CreateDirectory(directoryPath);
        AddMissingColumns();
        var isNew = !HasEntries;
        _stream = new FileStream(_filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        _streamWriter = new StreamWriter(_stream);
        _csvWriter = _streamWriter.CreateCsvWriter();
        if (isNew)
        {
            _csvWriter.WriteHeader<CsvTrainRegisterRecord>();
        }
        return _csvWriter;
    }

    // A register begun before entries of track changes were added lacks their columns: it gets them, empty, so that it is
    // read, and continued with rows as its header tells. Written beside it first, so that it is never half written.
    private void AddMissingColumns()
    {
        if (_csvWriter is not null || !HasEntries) return;
        using (var reader = new StreamReader(new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
        {
            if (reader.ReadLine()?.EndsWith(HeaderEndBeforeTrackChanges, StringComparison.Ordinal) != true) return;
        }
        var lines = File.ReadAllLines(_filePath);
        var upgradedPath = $"{_filePath}.upgraded";
        File.WriteAllLines(upgradedPath, lines.Select((line, i) => i == 0 ? $"{line}{TrackChangeColumns}" : line.Length == 0 ? line : $"{line},,"));
        File.Move(upgradedPath, _filePath, overwrite: true);
    }

    private void CloseWriter()
    {
        _csvWriter?.Dispose();
        _csvWriter = null;
        _streamWriter?.Dispose();
        _streamWriter = null;
        _stream?.Dispose();
        _stream = null;
    }
}
