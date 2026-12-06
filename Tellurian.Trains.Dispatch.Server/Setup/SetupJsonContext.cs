using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tellurian.Trains.Dispatch.Server.Setup;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, WriteIndented = true)]
[JsonSerializable(typeof(SetupState))]
internal sealed partial class SetupJsonContext : JsonSerializerContext;
