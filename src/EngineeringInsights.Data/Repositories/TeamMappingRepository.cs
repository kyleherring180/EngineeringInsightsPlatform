using EngineeringInsights.Application.Interfaces.Repositories;
using EngineeringInsights.Model.Identity;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Data.Repositories;

/// <inheritdoc cref="ITeamMappingRepository"/>
public sealed class TeamMappingRepository(InsightsDbContext database) : ITeamMappingRepository
{
    public async Task ApplyAsync(
        TeamMappingImport import,
        IReadOnlyList<TeamAssignment> assignments,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(import);
        ArgumentNullException.ThrowIfNull(assignments);

        var teamIds = assignments.Select(assignment => assignment.TeamId).Distinct().ToList();

        var known = await database.Teams
            .Where(team => teamIds.Contains(team.Id))
            .Select(team => team.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var assignment in assignments
            .DistinctBy(assignment => assignment.TeamId)
            .Where(assignment => !known.Contains(assignment.TeamId)))
        {
            // Constructed from the name, which is where the id came from in the first place, so
            // there is one derivation rather than two that could disagree.
            database.Teams.Add(new MappedTeam(assignment.TeamName));
        }

        var emails = assignments.Select(assignment => assignment.Email).ToList();

        var existing = await database.Users
            .Where(person => emails.Contains(person.Email))
            .ToDictionaryAsync(person => person.Email, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        foreach (var assignment in assignments)
        {
            if (existing.TryGetValue(assignment.Email, out var person))
            {
                person.UpdateFrom(
                    assignment.DisplayName, assignment.TeamId, import.Id, import.ImportedAt);
            }
            else
            {
                database.Users.Add(new MappedPerson(
                    assignment.Email,
                    assignment.DisplayName,
                    assignment.TeamId,
                    import.Id,
                    import.ImportedAt));
            }
        }

        database.TeamMappingImports.Add(import);

        // One SaveChanges, so the people, the teams they need and the import that explains them
        // are written in a single transaction. A file is accepted whole or not at all.
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<TeamMember>> GetMembersAsync(
        CancellationToken cancellationToken = default) =>
        await (
                from person in database.Users.AsNoTracking()
                join team in database.Teams.AsNoTracking() on person.TeamId equals team.Id
                select new TeamMember(person.Email, person.DisplayName, team.Id, team.Name))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<TeamMappingImport?> GetLatestImportAsync(CancellationToken cancellationToken = default) =>
        database.TeamMappingImports
            .AsNoTracking()
            .OrderByDescending(import => import.ImportedAt)
            // Version 7 ids are time-ordered, which settles two imports that land in the same
            // tick rather than leaving the newer mapping to chance.
            .ThenByDescending(import => import.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<MappedTeamSummary>> GetTeamsAsync(
        CancellationToken cancellationToken = default) =>
        // Ordered before the projection, because SQL cannot sort by a field of a record that
        // does not exist until the rows come back.
        await database.Teams
            .AsNoTracking()
            .OrderBy(team => team.Name)
            .Select(team => new MappedTeamSummary(
                team.Id, team.Name, database.Users.Count(person => person.TeamId == team.Id)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<bool> HasAnyPeopleAsync(CancellationToken cancellationToken = default) =>
        database.Users.AnyAsync(cancellationToken);
}
