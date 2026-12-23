using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

public sealed class MongoRecordingRepository(IMongoDatabase database) : IRecordingRepository
{
    public async Task<RecordingListDto> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var documents = await database.GetCollection<BsonDocument>("recordings")
            .Find(FilterDefinition<BsonDocument>.Empty)
            .Project<BsonDocument>(RecordingProjection)
            .Sort(Builders<BsonDocument>.Sort.Ascending("recordingId"))
            .ToListAsync(cancellationToken);
        var recordings = documents.Select(BsonMapping.ToRecording).ToList();

        return new RecordingListDto { Recordings = recordings, Count = recordings.Count };
    }

    public async Task<RecordingDto?> GetByIdAsync(
        string recordingId,
        CancellationToken cancellationToken = default)
    {
        var document = await database.GetCollection<BsonDocument>("recordings")
            .Find(Builders<BsonDocument>.Filter.Eq("recordingId", recordingId))
            .Project<BsonDocument>(RecordingProjection)
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : BsonMapping.ToRecording(document);
    }

    private static ProjectionDefinition<BsonDocument> RecordingProjection =>
        Builders<BsonDocument>.Projection
            .Include("recordingId")
            .Include("originalFileName")
            .Include("dataset")
            .Include("channelCount")
            .Include("bandCount")
            .Include("windowCount")
            .Include("meanPerclos")
            .Exclude("_id");
}
