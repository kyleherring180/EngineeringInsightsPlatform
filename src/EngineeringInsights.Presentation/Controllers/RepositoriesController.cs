using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Contracts.Estate;
using EngineeringInsights.Contracts.Ownership;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Presentation.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringInsights.Presentation.Controllers;

[Route("api/repositories")]
[Produces("application/json")]
public sealed class RepositoriesController(
    IEstateQueryService estate,
    IOwnershipOverrideService overrides,
    InsightsRules rules) : InsightsControllerBase
{
    /// <summary>One repository, its evidence, its corrections and how it has looked over time.</summary>
    [HttpGet("{repositoryId:guid}")]
    [ProducesResponseType<RepositoryDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RepositoryDetailResponse>> Get(
        Guid repositoryId, CancellationToken cancellationToken)
    {
        var result = await estate
            .GetRepositoryAsync(repositoryId, cancellationToken)
            .ConfigureAwait(false);

        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Unknown repository",
                detail: $"No snapshot of {repositoryId} exists in the current run.");
        }

        var (run, snapshot) = result.Value;

        var declared = await overrides.GetAsync(repositoryId, cancellationToken).ConfigureAwait(false);
        var history = await estate.GetHistoryAsync(repositoryId, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return new RepositoryDetailResponse(
            run.ToProvenance(rules),
            snapshot.ToContract(),
            [.. declared.Select(ContractMapping.ToContract)],
            [.. history.Select(ContractMapping.ToHistoryContract)]);
    }

    /// <summary>
    /// Declares who really owns a repository, overriding what we inferred.
    /// </summary>
    /// <remarks>
    /// Note what this is not: there is no "dismiss" or "hide" endpoint. A correction records a
    /// fact and improves the next sweep, where dismissing would hide the symptom and leave the
    /// inference just as wrong. It also means the rate of corrections is a usable measure of how
    /// well the rules are working.
    /// </remarks>
    [HttpPost("{repositoryId:guid}/owner")]
    [ProducesResponseType<OwnershipOverrideContract>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<OwnershipOverrideContract>> DeclareOwner(
        Guid repositoryId,
        [FromBody] DeclareOwnerRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var declared = await overrides
            .DeclareAsync(
                repositoryId,
                request.TeamId,
                request.TeamName,
                request.DeclaredBy,
                request.Reason,
                cancellationToken)
            .ConfigureAwait(false);

        if (declared is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Unknown repository",
                detail: $"{repositoryId} has not been seen in any collection run.");
        }

        return Created($"/api/repositories/{repositoryId}", declared.ToContract());
    }
}
