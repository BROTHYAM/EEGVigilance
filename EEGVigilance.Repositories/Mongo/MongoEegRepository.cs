using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

public sealed class MongoEegRepository(IMongoDatabase database) : IEegRepository
{
    public async Task<EegFeatureDto?> GetSeriesAsync(
        string recordingId,
        int channelIndex,
        string band,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("recordingId", recordingId),
            Builders<BsonDocument>.Filter.Eq("channelIndex", channelIndex),
            Builders<BsonDocument>.Filter.Eq("band", band),
            Builders<BsonDocument>.Filter.Eq("featureType", "psd_movingAve"));
        var document = await database.GetCollection<BsonDocument>("eeg_features")
            .Find(filter)
            .Project<BsonDocument>(SeriesProjection)
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : BsonMapping.ToEegFeature(document);
    }

    public async Task<EegHeatmapDto?> GetHeatmapAsync(
        string recordingId,
        string band,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("recordingId", recordingId),
            Builders<BsonDocument>.Filter.Eq("band", band),
            Builders<BsonDocument>.Filter.Eq("featureType", "psd_movingAve"));
        var documents = await database.GetCollection<BsonDocument>("eeg_features")
            .Find(filter)
            .Project<BsonDocument>(SeriesProjection)
            .Sort(Builders<BsonDocument>.Sort.Ascending("channelIndex"))
            .ToListAsync(cancellationToken);
        if (documents.Count == 0)
        {
            return null;
        }

        var rows = documents.Select(document => new EegHeatmapRowDto
        {
            ChannelIndex = document["channelIndex"].ToInt32(),
            Values = BsonMapping.Values(document, "values")
        }).ToList();

        return new EegHeatmapDto
        {
            RecordingId = recordingId,
            Band = band,
            WindowCount = rows[0].Values.Length,
            Rows = rows
        };
    }

    private static ProjectionDefinition<BsonDocument> SeriesProjection =>
        Builders<BsonDocument>.Projection
            .Include("recordingId")
            .Include("channelIndex")
            .Include("band")
            .Include("featureType")
            .Include("values")
            .Exclude("_id");
}
