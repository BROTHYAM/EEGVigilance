using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.SeedData;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

public sealed class MongoPerclosRepository(IMongoDatabase database) : IPerclosRepository
{
    public async Task<PerclosDto?> GetByRecordingIdAsync(
        string recordingId,
        CancellationToken cancellationToken = default)
    {
        var document = await database.GetCollection<BsonDocument>("perclos")
            .Find(Builders<BsonDocument>.Filter.Eq("recordingId", recordingId))
            .Project<BsonDocument>(Builders<BsonDocument>.Projection
                .Include("recordingId")
                .Include("values")
                .Exclude("_id"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : BsonMapping.ToPerclos(document);
    }
}
