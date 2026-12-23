using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Shared.Api;
using Microsoft.AspNetCore.Mvc;

namespace EEGVigilance.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController(IDashboardRepository repository) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await repository.GetSummaryAsync(cancellationToken);
        return summary is null ? NotFound() : Ok(summary);
    }
}
