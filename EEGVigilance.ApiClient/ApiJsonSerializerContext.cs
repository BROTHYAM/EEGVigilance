using System.Text.Json.Serialization;
using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;

namespace EEGVigilance.ApiClient;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    GenerationMode = JsonSourceGenerationMode.Default)]
[JsonSerializable(typeof(DatasetMetadataDto))]
[JsonSerializable(typeof(FrequencyBandDto))]
[JsonSerializable(typeof(RecordingDto))]
[JsonSerializable(typeof(RecordingListDto))]
[JsonSerializable(typeof(PerclosDto))]
[JsonSerializable(typeof(EegFeatureDto))]
[JsonSerializable(typeof(EegHeatmapDto))]
[JsonSerializable(typeof(EegHeatmapRowDto))]
[JsonSerializable(typeof(DashboardSummaryDto))]
public partial class ApiJsonSerializerContext : JsonSerializerContext;
