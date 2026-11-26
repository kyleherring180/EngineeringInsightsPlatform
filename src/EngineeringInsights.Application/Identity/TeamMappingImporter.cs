using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Model.Identity;
using Microsoft.Extensions.Logging;

namespace EngineeringInsights.Application.Identity;

/// <summary>What one import attempt did, or why it did nothing.</summary>
public sealed record TeamMappingImportResult(
    bool Accepted,
    Guid? ImportId,
    string Source,
    int PeopleImported,
    int TeamsImported,
    IReadOnlyList<string> Errors);

/// <summary>
/// Imports a user-to-team CSV into the User and Team tables.
/// </summary>
/// <remarks>
/// <para>
/// All or nothing. A file with a single bad row is rejected whole, rather than importing the rows
/// that happened to parse: a half-applied mapping is worse than no new mapping, because the gaps
/// look exactly like people who have left.
/// </para>
/// <para>
/// An accepted file updates the people it names and leaves everybody else alone. Replacing the
/// table instead would mean one department's export silently deleted every other department, and
/// a partial file is the normal case rather than the exception.
/// </para>
/// <para>
/// Deciding what the file means happens here, with no database in sight; writing it happens in
/// one operation behind <see cref="ITeamMappingRepository.ApplyAsync"/>.
/// </para>
/// </remarks>
public sealed class TeamMappingImporter(
    ITeamMappingRepository mapping,
    TimeProvider clock,
    ILogger<TeamMappingImporter> logger) : ITeamMappingImporter
{
    public async Task<TeamMappingImportResult> ImportAsync(
        string? csv, string source, CancellationToken cancellationToken = default)
    {
        var parsed = TeamMappingCsv.Parse(csv);

        if (!parsed.IsValid)
        {
            logger.LogWarning(
                "Rejected the team mapping from {Source}: {Errors}",
                source, string.Join(" ", parsed.Errors));

            return new TeamMappingImportResult(false, null, source, 0, 0, parsed.Errors);
        }

        // The team's identifier comes from its name, so the same team keeps the same id across
        // imports and the overrides recorded against it survive.
        var assignments = parsed.Rows
            .Select(row => new TeamAssignment(
                row.Email, row.DisplayName, TeamIdentity.ForName(row.TeamName), row.TeamName.Trim()))
            .ToList();

        var teams = assignments.Select(assignment => assignment.TeamId).Distinct().Count();

        var import = new TeamMappingImport(source, clock.GetUtcNow(), assignments.Count, teams);

        await mapping.ApplyAsync(import, assignments, cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Imported {People} person(s) across {Teams} team(s) from {Source}.",
            assignments.Count, teams, source);

        return new TeamMappingImportResult(
            true, import.Id, import.Source, assignments.Count, teams, []);
    }
}
