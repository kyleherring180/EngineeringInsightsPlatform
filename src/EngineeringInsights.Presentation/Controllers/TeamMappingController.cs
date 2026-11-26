using EngineeringInsights.Application.Identity;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Contracts.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringInsights.Presentation.Controllers;

/// <summary>
/// The imported user-to-team mapping: what is in it, and how to replace it.
/// </summary>
/// <remarks>
/// Team membership comes from a file rather than from Entra ID because Entra is grouped for access
/// control, which commonly stops at the domain level while the teams this platform is about sit
/// inside a domain. The cost is that the mapping is only as current as the last upload, so every
/// answer that rests on it says which file it came from and when.
/// </remarks>
[Route("api/team-mapping")]
[Produces("application/json")]
public sealed class TeamMappingController(
    ITeamMappingDirectory mapping, ITeamMappingImporter importer) : InsightsControllerBase
{
    /// <summary>A CSV larger than this is a mistake rather than an organisation chart.</summary>
    private const long MaximumBytes = 5 * 1024 * 1024;

    /// <summary>Who is mapped to which team, and which import it came from.</summary>
    [HttpGet]
    [ProducesResponseType<TeamMappingContract>(StatusCodes.Status200OK)]
    public async Task<ActionResult<TeamMappingContract>> Get(CancellationToken cancellationToken) =>
        ToContract(await mapping.GetSummaryAsync(cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Imports a user-to-team CSV: <c>email,name,team</c>.
    /// </summary>
    /// <remarks>
    /// The file updates the people it names and leaves everybody else alone, so a partial export
    /// is safe to upload. A file with any bad row is rejected whole and nothing is written, because
    /// a half-applied mapping makes missing rows look like people who have left.
    /// </remarks>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<TeamMappingImportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TeamMappingImportResponse>> Post(
        IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return ValidationProblem("Attach a CSV file with the columns email, name and team.");
        }

        if (file.Length > MaximumBytes)
        {
            return ValidationProblem(
                $"That file is {file.Length / 1024 / 1024}MB. The limit is {MaximumBytes / 1024 / 1024}MB.");
        }

        string csv;

        await using (var stream = file.OpenReadStream())
        using (var reader = new StreamReader(stream))
        {
            csv = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = await importer
            .ImportAsync(csv, file.FileName, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Accepted)
        {
            // Every problem at once rather than one per upload: somebody fixing an export wants
            // the list, not a conversation.
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("file", error);
            }

            return ValidationProblem(ModelState);
        }

        var summary = await mapping.GetSummaryAsync(cancellationToken).ConfigureAwait(false);

        return new TeamMappingImportResponse(
            true, result.PeopleImported, result.TeamsImported, ToContract(summary));
    }

    private static TeamMappingContract ToContract(TeamMappingSummary summary) =>
        new(summary.PeopleMapped,
            summary.Source,
            summary.ImportedAt,
            [.. summary.Teams.Select(team =>
                new MappedTeamContract(team.TeamId, team.TeamName, team.PeopleCount))]);
}
