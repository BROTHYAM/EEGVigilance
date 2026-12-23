using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;
using Refit;

namespace EEGVigilance.ApiClient;

public interface IEegVigilanceApi
{
    [Get("/api/dataset/metadata")]
    Task<DatasetMetadataDto> GetDatasetMetadataAsync(CancellationToken cancellationToken = default);

    [Get("/api/dashboard/summary")]
    Task<DashboardSummaryDto> GetDashboardSummaryAsync(CancellationToken cancellationToken = default);

    [Get("/api/recordings")]
    Task<RecordingListDto> GetRecordingsAsync(CancellationToken cancellationToken = default);

    [Get("/api/recordings/{recordingId}")]
    Task<RecordingDto> GetRecordingAsync(string recordingId, CancellationToken cancellationToken = default);

    [Get("/api/recordings/{recordingId}/perclos")]
    Task<PerclosDto> GetPerclosAsync(string recordingId, CancellationToken cancellationToken = default);

    [Get("/api/recordings/{recordingId}/eeg")]
    Task<EegFeatureDto> GetEegSeriesAsync(
        string recordingId,
        [AliasAs("channel")] int channelIndex,
        [AliasAs("band")] string band,
        CancellationToken cancellationToken = default);

    [Get("/api/recordings/{recordingId}/heatmap")]
    Task<EegHeatmapDto> GetHeatmapAsync(
        string recordingId,
        [AliasAs("band")] string band,
        CancellationToken cancellationToken = default);
}
