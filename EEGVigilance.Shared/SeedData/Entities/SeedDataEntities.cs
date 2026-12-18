namespace EEGVigilance.Shared.SeedData.Entities;

public sealed class DatasetMetadataEntity
{
    public required string Dataset { get; init; }
    public required string Source { get; init; }
    public required string FeatureType { get; init; }
    public required string Description { get; init; }
    public required int RecordingCount { get; init; }
    public required int ChannelCount { get; init; }
    public required int ChannelIndexBase { get; init; }
    public required int WindowCount { get; init; }
    public required int WindowIndexBase { get; init; }
    public required string WindowOrder { get; init; }
    public required bool TemporalAlignmentVerified { get; init; }
    public required List<FrequencyBandEntity> Bands { get; init; }
}

public sealed class FrequencyBandEntity
{
    public required string Name { get; init; }
    public required double MinHz { get; init; }
    public required double MaxHz { get; init; }
}

public sealed class RecordingEntity
{
    public required string RecordingId { get; init; }
    public required string OriginalFileName { get; init; }
    public required string Dataset { get; init; }
    public required int ChannelCount { get; init; }
    public required int BandCount { get; init; }
    public required int WindowCount { get; init; }
    public required double MeanPerclos { get; init; }
}

public sealed class EegFeatureEntity
{
    public required string RecordingId { get; init; }
    public required int ChannelIndex { get; init; }
    public required string Band { get; init; }
    public required string FeatureType { get; init; }
    public required double[] Values { get; init; }
}

public sealed class PerclosEntity
{
    public required string RecordingId { get; init; }
    public required double[] Values { get; init; }
}
