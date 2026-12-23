using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.SeedData;
using Microsoft.AspNetCore.Mvc;

namespace EEGVigilance.Api.Controllers;

[ApiController]
[Route("api/dataset")]
public sealed class DatasetController(IDatasetRepository repository) : ControllerBase
{
    [HttpGet("metadata")]
    [ProducesResponseType<DatasetMetadataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DatasetMetadataDto>> GetMetadata(CancellationToken cancellationToken)
    {
        var metadata = await repository.GetMetadataAsync(cancellationToken);
        return metadata is null ? NotFound() : Ok(metadata);
    }
}
