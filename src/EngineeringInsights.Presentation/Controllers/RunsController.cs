using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Contracts.Runs;
using EngineeringInsights.Presentation.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringInsights.Presentation.Controllers;

[Route("api/runs")]
[Produces("application/json")]
public sealed class RunsController(
    IEstateQueryService estate,
    ICollectionService collection,
    TimeProvider clock) : InsightsControllerBase
{
    /// <summary>Collection runs, newest first — the audit trail behind any verdict.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RunContract>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RunContract>>> Get(
        [FromQuery] int limit = 20, CancellationToken cancellationToken = default)
    {
        var runs = await estate
            .GetRunsAsync(Math.Clamp(limit, 1, 200), cancellationToken)
            .ConfigureAwait(false);

        return Ok(runs.Select(ContractMapping.ToContract).ToList());
    }

    /// <summary>
    /// Sweeps now, rather than waiting for the daily schedule.
    /// </summary>
    /// <remarks>
    /// A POST because it costs platform API quota. The schedule is the normal path; this exists so
    /// a correction can be applied immediately and so the MVP can be demonstrated on request.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<SweepResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SweepResponse>> Post(CancellationToken cancellationToken)
    {
        var result = await collection
            .SweepAsync(clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        var run = (await estate.GetRunsAsync(1, cancellationToken).ConfigureAwait(false))[0];

        return Created(
            $"/api/runs/{result.CollectionRunId}",
            new SweepResponse(
                run.ToContract(),
                result.ProjectsSwept,
                result.PeopleMapped,
                result.TeamMappingAvailable));
    }
}
