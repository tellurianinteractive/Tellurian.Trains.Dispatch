using System.Text.Json;

namespace Tellurian.Trains.Dispatch.Server.Setup;

// The setup file and the plan databases, in the setup folder ("Setup:Folder", by default Data under the content root).
public sealed partial class SetupStore(IConfiguration configuration, IWebHostEnvironment environment, ILogger<SetupStore> logger)
{
    private const string FileName = "setup.json";
    private const string DefaultFolder = "Data";
    private const string StateFolderName = "State";

    private string Folder
    {
        get
        {
            var folder = configuration["Setup:Folder"];
            folder = string.IsNullOrWhiteSpace(folder) ? DefaultFolder : folder;
            return Path.IsPathRooted(folder) ? folder : Path.Combine(environment.ContentRootPath, folder);
        }
    }

    private string FilePath => Path.Combine(Folder, FileName);

    // The folder the dispatch state is recorded in, kept for a restart: "DispatchState:Folder", by default State in the setup folder.
    public string StateFolder
    {
        get
        {
            var folder = configuration["DispatchState:Folder"];
            if (string.IsNullOrWhiteSpace(folder)) return Path.Combine(Folder, StateFolderName);
            return Path.IsPathRooted(folder) ? folder : Path.Combine(environment.ContentRootPath, folder);
        }
    }

    public SetupState Load()
    {
        if (!File.Exists(FilePath)) return new SetupState();
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(FilePath), SetupJsonContext.Default.SetupState) ?? new SetupState();
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            LogUnreadable(ex, FilePath);
            return new SetupState();
        }
    }

    public async Task SaveAsync(SetupState state, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Folder);
        await File.WriteAllTextAsync(FilePath, JsonSerializer.Serialize(state, SetupJsonContext.Default.SetupState), cancellationToken);
    }

    // The database a plan is imported into, named after the plan.
    public string DatabasePathFor(string planName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var fileName = new string([.. planName.Select(c => invalid.Contains(c) ? '_' : c)]);
        return Path.Combine(Folder, $"{(string.IsNullOrWhiteSpace(fileName) ? "plan" : fileName)}.db");
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The setup file {SetupFilePath} cannot be read; the setup starts over.")]
    private partial void LogUnreadable(Exception exception, string setupFilePath);
}
