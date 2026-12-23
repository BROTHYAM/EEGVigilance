using EEGVigilance.Shared.SeedData;

namespace EEGVigilance.Shared.Api;

public sealed class DashboardSummaryDto
{
    public required int RecordingCount { get; init; }
    public required int EegSeriesCount { get; init; }
    public required int PerclosSeriesCount { get; init; }
    public required long TotalSeriesValueCount { get; init; }
    public required int ChannelCount { get; init; }
    public required int BandCount { get; init; }
    public required int WindowCount { get; init; }
    public required double MinMeanPerclos { get; init; }
    public required double MedianMeanPerclos { get; init; }
    public required double MaxMeanPerclos { get; init; }
    public required bool TemporalAlignmentVerified { get; init; }
}

public sealed class EegHeatmapDto
{
    public required string RecordingId { get; init; }
    public required string Band { get; init; }
    public required int WindowCount { get; init; }
    public required List<EegHeatmapRowDto> Rows { get; init; }
}

public sealed class EegHeatmapRowDto
{
    public required int ChannelIndex { get; init; }
    public required double[] Values { get; init; }
}

public sealed class RecordingListDto
{
    public required List<RecordingDto> Recordings { get; init; }
    public required int Count { get; init; }
}
