using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.Api;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

public sealed class MongoDashboardRepository(
    IMongoDatabase database,
    IDatasetRepository datasetRepository,
    IRecordingRepository recordingRepository) : IDashboardRepository
{
    public async Task<DashboardSummaryDto?> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var metadata = await datasetRepository.GetMetadataAsync(cancellationToken);
        if (metadata is null)
        {
            return null;
        }

        var recordingsTask = recordingRepository.GetAllAsync(cancellationToken);
        var eegCountTask = database.GetCollection<BsonDocument>("eeg_features")
            .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken);
        var perclosCountTask = database.GetCollection<BsonDocument>("perclos")
            .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty, cancellationToken: cancellationToken);

        await Task.WhenAll(recordingsTask, eegCountTask, perclosCountTask);
        var means = recordingsTask.Result.Recordings
            .Select(recording => recording.MeanPerclos)
            .Order()
            .ToArray();
        if (means.Length == 0)
        {
            return null;
        }

        var eegCount = checked((int)eegCountTask.Result);
        var perclosCount = checked((int)perclosCountTask.Result);
        var totalSeriesValueCount = checked((eegCountTask.Result + perclosCountTask.Result) * metadata.WindowCount);

        return new DashboardSummaryDto
        {
            RecordingCount = recordingsTask.Result.Count,
            EegSeriesCount = eegCount,
            PerclosSeriesCount = perclosCount,
            TotalSeriesValueCount = totalSeriesValueCount,
            ChannelCount = metadata.ChannelCount,
            BandCount = metadata.Bands.Count,
            WindowCount = metadata.WindowCount,
            MinMeanPerclos = means[0],
            MedianMeanPerclos = means[means.Length / 2],
            MaxMeanPerclos = means[^1],
            TemporalAlignmentVerified = metadata.TemporalAlignmentVerified
        };
    }
}
