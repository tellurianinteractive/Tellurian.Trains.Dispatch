using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tellurian.Trains.Dispatch.Shared;

/// <summary>
/// Source-generated JSON contracts for the API's data, with web defaults (camelCase names).
/// The trimmed, AOT-compiled client uses only these, since it serializes nothing by reflection.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(StartData))]
[JsonSerializable(typeof(List<DispatcherSummaryData>))]
[JsonSerializable(typeof(DispatcherData))]
[JsonSerializable(typeof(StationDisplayData))]
[JsonSerializable(typeof(TrainRegisterDisplayData))]
[JsonSerializable(typeof(TrainOverviewDisplayData))]
[JsonSerializable(typeof(TextsData))]
[JsonSerializable(typeof(ActionResultData))]
[JsonSerializable(typeof(DispatchStateChangedEvent))]
[JsonSerializable(typeof(TrainStateChangedEvent))]
[JsonSerializable(typeof(ControlPointPassedEvent))]
[JsonSerializable(typeof(TrackChangedEvent))]
[JsonSerializable(typeof(ClockChangedEvent))]
[JsonSerializable(typeof(DispatcherChangedEvent))]
[JsonSerializable(typeof(LineAgreementChangedEvent))]
[JsonSerializable(typeof(ClockData))]
[JsonSerializable(typeof(SetupData))]
[JsonSerializable(typeof(PaneSideData))]
[JsonSerializable(typeof(SetupResultData))]
[JsonSerializable(typeof(ErrorData))]
public sealed partial class DispatchJsonContext : JsonSerializerContext;
