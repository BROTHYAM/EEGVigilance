using EEGVigilance.Shared.SeedData.Entities;

namespace EEGVigilance.Shared.SeedData;

public static class SeedDataEntityMapper
{
    public static DatasetMetadataEntity ToEntity(DatasetMetadataDto dto) => new()
    {
        Dataset = dto.Dataset,
        Source = dto.Source,
        FeatureType = dto.FeatureType,
        Description = dto.Description,
        RecordingCount = dto.RecordingCount,
        ChannelCount = dto.ChannelCount,
        ChannelIndexBase = dto.ChannelIndexBase,
        WindowCount = dto.WindowCount,
        WindowIndexBase = dto.WindowIndexBase,
        WindowOrder = dto.WindowOrder,
        TemporalAlignmentVerified = dto.TemporalAlignmentVerified,
        Bands = dto.Bands.Select(ToEntity).ToList()
    };

    public static FrequencyBandEntity ToEntity(FrequencyBandDto dto) => new()
    {
        Name = dto.Name,
        MinHz = dto.MinHz,
        MaxHz = dto.MaxHz
    };

    public static RecordingEntity ToEntity(RecordingDto dto) => new()
    {
        RecordingId = dto.RecordingId,
        OriginalFileName = dto.OriginalFileName,
        Dataset = dto.Dataset,
        ChannelCount = dto.ChannelCount,
        BandCount = dto.BandCount,
        WindowCount = dto.WindowCount,
        MeanPerclos = dto.MeanPerclos
    };

    public static EegFeatureEntity ToEntity(EegFeatureDto dto) => new()
    {
        RecordingId = dto.RecordingId,
        ChannelIndex = dto.ChannelIndex,
        Band = dto.Band,
        FeatureType = dto.FeatureType,
        Values = dto.Values
    };

    public static PerclosEntity ToEntity(PerclosDto dto) => new()
    {
        RecordingId = dto.RecordingId,
        Values = dto.Values
    };
}
