using EEGVigilance.Shared.SeedData;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Repositories.Mongo;

internal static class BsonMapping
{
    public static DatasetMetadataDto ToDatasetMetadata(BsonDocument document) => new()
    {
        Dataset = String(document, "dataset"),
        Source = String(document, "source"),
        FeatureType = String(document, "featureType"),
        Description = String(document, "description"),
        RecordingCount = Int32(document, "recordingCount"),
        ChannelCount = Int32(document, "channelCount"),
        ChannelIndexBase = Int32(document, "channelIndexBase"),
        WindowCount = Int32(document, "windowCount"),
        WindowIndexBase = Int32(document, "windowIndexBase"),
        WindowOrder = String(document, "windowOrder"),
        TemporalAlignmentVerified = Boolean(document, "temporalAlignmentVerified"),
        Bands = document["bands"].AsBsonArray.Select(band =>
        {
            var item = band.AsBsonDocument;
            return new FrequencyBandDto
            {
                Name = String(item, "name"),
                MinHz = Double(item, "minHz"),
                MaxHz = Double(item, "maxHz")
            };
        }).ToList()
    };

    public static RecordingDto ToRecording(BsonDocument document) => new()
    {
        RecordingId = String(document, "recordingId"),
        OriginalFileName = String(document, "originalFileName"),
        Dataset = String(document, "dataset"),
        ChannelCount = Int32(document, "channelCount"),
        BandCount = Int32(document, "bandCount"),
        WindowCount = Int32(document, "windowCount"),
        MeanPerclos = Double(document, "meanPerclos")
    };

    public static PerclosDto ToPerclos(BsonDocument document) => new()
    {
        RecordingId = String(document, "recordingId"),
        Values = Values(document, "values")
    };

    public static EegFeatureDto ToEegFeature(BsonDocument document) => new()
    {
        RecordingId = String(document, "recordingId"),
        ChannelIndex = Int32(document, "channelIndex"),
        Band = String(document, "band"),
        FeatureType = String(document, "featureType"),
        Values = Values(document, "values")
    };

    public static double[] Values(BsonDocument document, string field) =>
        document[field].AsBsonArray.Select(value => value.ToDouble()).ToArray();

    private static string String(BsonDocument document, string field) => document[field].AsString;
    private static int Int32(BsonDocument document, string field) => document[field].ToInt32();
    private static double Double(BsonDocument document, string field) => document[field].ToDouble();
    private static bool Boolean(BsonDocument document, string field) => document[field].ToBoolean();
}
