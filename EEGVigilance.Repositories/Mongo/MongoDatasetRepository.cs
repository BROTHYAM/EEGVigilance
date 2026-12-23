using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.SeedData;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

public sealed class MongoDatasetRepository(IMongoDatabase database) : IDatasetRepository
{
    public async Task<DatasetMetadataDto?> GetMetadataAsync(CancellationToken cancellationToken = default)
    {
        var document = await database.GetCollection<BsonDocument>("dataset_metadata")
            .Find(Builders<BsonDocument>.Filter.Eq("dataset", "SEED-VIG"))
            .Project<BsonDocument>(Builders<BsonDocument>.Projection.Exclude("_id"))
            .FirstOrDefaultAsync(cancellationToken);

        return document is null ? null : BsonMapping.ToDatasetMetadata(document);
    }
}
