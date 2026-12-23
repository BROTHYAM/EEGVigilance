using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.Api;
using EEGVigilance.Shared.SeedData;
using Microsoft.AspNetCore.Mvc;

namespace EEGVigilance.Api.Controllers;

[ApiController]
[Route("api/recordings")]
public sealed class RecordingsController(
    IRecordingRepository recordingRepository,
    IDatasetRepository datasetRepository,
    IPerclosRepository perclosRepository,
    IEegRepository eegRepository) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<RecordingListDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RecordingListDto>> GetAll(CancellationToken cancellationToken) =>
        Ok(await recordingRepository.GetAllAsync(cancellationToken));

    [HttpGet("{recordingId}")]
    [ProducesResponseType<RecordingDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecordingDto>> GetById(string recordingId, CancellationToken cancellationToken)
    {
        var recording = await recordingRepository.GetByIdAsync(recordingId, cancellationToken);
        return recording is null ? NotFound() : Ok(recording);
    }

    [HttpGet("{recordingId}/perclos")]
    [ProducesResponseType<PerclosDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PerclosDto>> GetPerclos(
        string recordingId,
        CancellationToken cancellationToken)
    {
        var recording = await recordingRepository.GetByIdAsync(recordingId, cancellationToken);
        if (recording is null)
        {
            return NotFound();
        }

        var series = await perclosRepository.GetByRecordingIdAsync(recordingId, cancellationToken);
        return series is null ? NotFound() : Ok(series);
    }

    [HttpGet("{recordingId}/eeg")]
    [ProducesResponseType<EegFeatureDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EegFeatureDto>> GetEeg(
        string recordingId,
        [FromQuery(Name = "channel")] int channel,
        [FromQuery] string band,
        CancellationToken cancellationToken)
    {
        var recording = await recordingRepository.GetByIdAsync(recordingId, cancellationToken);
        if (recording is null)
        {
            return NotFound();
        }

        var validationError = await ValidateFiltersAsync(recording, channel, band, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var series = await eegRepository.GetSeriesAsync(recordingId, channel, band, cancellationToken);
        return series is null ? NotFound() : Ok(series);
    }

    [HttpGet("{recordingId}/heatmap")]
    [ProducesResponseType<EegHeatmapDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EegHeatmapDto>> GetHeatmap(
        string recordingId,
        [FromQuery] string band,
        CancellationToken cancellationToken)
    {
        var recording = await recordingRepository.GetByIdAsync(recordingId, cancellationToken);
        if (recording is null)
        {
            return NotFound();
        }

        var validationError = await ValidateFiltersAsync(recording, null, band, cancellationToken);
        if (validationError is not null)
        {
            return validationError;
        }

        var heatmap = await eegRepository.GetHeatmapAsync(recordingId, band, cancellationToken);
        if (heatmap is null || heatmap.Rows.Count != recording.ChannelCount)
        {
            return NotFound();
        }

        return Ok(heatmap);
    }

    private async Task<ActionResult?> ValidateFiltersAsync(
        RecordingDto recording,
        int? channel,
        string? band,
        CancellationToken cancellationToken)
    {
        if (channel is < 1 || channel > recording.ChannelCount)
        {
            return BadRequest($"Channel must be between 1 and {recording.ChannelCount}.");
        }

        var metadata = await datasetRepository.GetMetadataAsync(cancellationToken);
        if (metadata is null)
        {
            return NotFound("Dataset metadata was not found.");
        }

        if (string.IsNullOrWhiteSpace(band) ||
            !metadata.Bands.Any(item => string.Equals(item.Name, band, StringComparison.Ordinal)))
        {
            return BadRequest("Band must match one of the configured dataset bands.");
        }

        return null;
    }
}
