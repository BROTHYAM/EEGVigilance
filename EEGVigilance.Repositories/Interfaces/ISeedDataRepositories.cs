using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;

namespace EEGVigilance.Repositories.Interfaces;

public interface IDatasetRepository
{
    Task<DatasetMetadataDto?> GetMetadataAsync(CancellationToken cancellationToken = default);
}

public interface IRecordingRepository
{
    Task<RecordingListDto> GetAllAsync(CancellationToken cancellationToken = default);
    Task<RecordingDto?> GetByIdAsync(string recordingId, CancellationToken cancellationToken = default);
}

public interface IPerclosRepository
{
    Task<PerclosDto?> GetByRecordingIdAsync(string recordingId, CancellationToken cancellationToken = default);
}

public interface IEegRepository
{
    Task<EegFeatureDto?> GetSeriesAsync(
        string recordingId,
        int channelIndex,
        string band,
        CancellationToken cancellationToken = default);

    Task<EegHeatmapDto?> GetHeatmapAsync(
        string recordingId,
        string band,
        CancellationToken cancellationToken = default);
}

public interface IDashboardRepository
{
    Task<DashboardSummaryDto?> GetSummaryAsync(CancellationToken cancellationToken = default);
}
