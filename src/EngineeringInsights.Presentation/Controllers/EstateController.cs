using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Contracts.Estate;
using EngineeringInsights.Model.Repositories;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Presentation.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringInsights.Presentation.Controllers;

[Route("api/estate")]
[Produces("application/json")]
public sealed class EstateController(IEstateQueryService estate, InsightsRules rules)
    : InsightsControllerBase
{
    /// <summary>The current estate: every repository, its status, its owner and the evidence.</summary>
    /// <param name="status">Optionally narrow to Active, Dormant or Unknown.</param>
    /// <param name="ownerTeamId">Optionally narrow to one owning team.</param>
    /// <param name="unowned">When true, only repositories with no owner we could identify.</param>
    [HttpGet]
    [ProducesResponseType<EstateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstateResponse>> Get(
        [FromQuery] string? status,
        [FromQuery] Guid? ownerTeamId,
        [FromQuery] bool? unowned,
        CancellationToken cancellationToken)
    {
        if (!TryParseFilter<MaintenanceStatus>(status, out var parsed, out var error))
        {
            return error!;
        }

        var view = await estate
            .GetEstateAsync(parsed, ownerTeamId, unowned, cancellationToken)
            .ConfigureAwait(false);

        return view is null ? NoCompletedRun() : view.ToContract(rules);
    }
}
