using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Application.Interfaces.Services;
using EngineeringInsights.Model.Identity;

namespace EngineeringInsights.Application.Identity;

/// <summary>The mapping as it stands: who is in it, and where it came from.</summary>
public sealed record TeamMappingSummary(
    int PeopleMapped,
    string? Source,
    DateTimeOffset? ImportedAt,
    IReadOnlyList<MappedTeamSummary> Teams);

/// <inheritdoc cref="ITeamMappingDirectory"/>
public sealed class TeamMappingDirectory(ITeamMappingRepository mapping) : ITeamMappingDirectory
{
    public async Task<TeamDirectory> GetDirectoryAsync(CancellationToken cancellationToken = default)
    {
        var people = await mapping.GetMembersAsync(cancellationToken).ConfigureAwait(false);
        var latest = await mapping.GetLatestImportAsync(cancellationToken).ConfigureAwait(false);

        return new TeamDirectory(
            people,
            latest is null ? null : new TeamMappingProvenance(latest.Source, latest.ImportedAt));
    }

    public async Task<TeamMappingSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var teams = await mapping.GetTeamsAsync(cancellationToken).ConfigureAwait(false);
        var latest = await mapping.GetLatestImportAsync(cancellationToken).ConfigureAwait(false);

        return new TeamMappingSummary(
            teams.Sum(team => team.PeopleCount), latest?.Source, latest?.ImportedAt, teams);
    }

    public async Task<bool> IsEmptyAsync(CancellationToken cancellationToken = default) =>
        !await mapping.HasAnyPeopleAsync(cancellationToken).ConfigureAwait(false);
}
