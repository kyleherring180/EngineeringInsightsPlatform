using EngineeringInsights.Model.Identity;
using EngineeringInsights.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Tests.Identity;

/// <summary>
/// What an import does to the User and Team tables.
/// </summary>
public sealed class TeamMappingImporterTests
{
    private const string Mapping =
        """
        email,name,team
        ana@example-bank.test,Ana Silva,Payments Platform
        dirk@example-bank.test,Dirk Visser,Core Banking
        """;

    [Fact]
    public async Task An_accepted_file_fills_the_mapping_and_records_where_it_came_from()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        var result = await harness.Importer.ImportAsync(Mapping, "november-export.csv");

        Assert.True(result.Accepted);
        Assert.Equal(2, result.PeopleImported);
        Assert.Equal(2, result.TeamsImported);

        var directory = await harness.Mapping.GetDirectoryAsync();

        Assert.Equal("Payments Platform", directory.Find("ana@example-bank.test")!.TeamName);
        Assert.Equal("november-export.csv", directory.Provenance!.Source);
    }

    /// <remarks>
    /// All or nothing. A half-applied mapping is worse than no new mapping: the rows that failed
    /// look exactly like people who have left the organisation.
    /// </remarks>
    [Fact]
    public async Task A_rejected_file_changes_nothing_at_all()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        await harness.Importer.ImportAsync(Mapping, "november-export.csv");

        var result = await harness.Importer.ImportAsync(
            """
            email,name,team
            ben@example-bank.test,Ben Okafor,Payments Platform
            ben@example-bank.test,Ben Okafor,Core Banking
            """,
            "december-export.csv");

        Assert.False(result.Accepted);
        Assert.NotEmpty(result.Errors);

        var directory = await harness.Mapping.GetDirectoryAsync();

        Assert.Null(directory.Find("ben@example-bank.test"));
        Assert.Equal(2, directory.MemberCount);

        // Including the provenance: a rejected upload must not look like the mapping in force.
        Assert.Equal("november-export.csv", directory.Provenance!.Source);
    }

    /// <remarks>
    /// Partial exports are the normal case — one department, one domain — so an import updates the
    /// people it names rather than replacing the table. Replacing would mean uploading the
    /// payments export silently deleted everybody else.
    /// </remarks>
    [Fact]
    public async Task A_later_file_updates_the_people_it_names_and_leaves_the_rest_alone()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        await harness.Importer.ImportAsync(Mapping, "november-export.csv");

        var moved = await harness.Importer.ImportAsync(
            "email,name,team\nana@example-bank.test,Ana Silva,Platform Engineering",
            "december-export.csv");

        Assert.True(moved.Accepted);

        var directory = await harness.Mapping.GetDirectoryAsync();

        Assert.Equal("Platform Engineering", directory.Find("ana@example-bank.test")!.TeamName);
        Assert.Equal("Core Banking", directory.Find("dirk@example-bank.test")!.TeamName);
        Assert.Equal("december-export.csv", directory.Provenance!.Source);
    }

    [Fact]
    public async Task A_team_keeps_its_identifier_across_imports_so_corrections_survive()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        await harness.Importer.ImportAsync(Mapping, "november-export.csv");

        var before = (await harness.Mapping.GetDirectoryAsync())
            .Find("ana@example-bank.test")!.TeamId;

        await harness.Importer.ImportAsync(
            "email,name,team\nben@example-bank.test,Ben Okafor,payments platform",
            "december-export.csv");

        var after = (await harness.Mapping.GetDirectoryAsync())
            .Find("ben@example-bank.test")!.TeamId;

        Assert.Equal(before, after);

        // And the team was not duplicated under a second identifier.
        Assert.Equal(2, await harness.Database.Teams.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Every_accepted_import_is_recorded_so_an_old_run_can_still_be_explained()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        await harness.Importer.ImportAsync(Mapping, "november-export.csv");
        await harness.Importer.ImportAsync(Mapping, "december-export.csv");

        var imports = await harness.Database.TeamMappingImports
            .OrderBy(import => import.ImportedAt)
            .ToListAsync(CancellationToken.None);

        Assert.Equal(2, imports.Count);
        Assert.Equal("november-export.csv", imports[0].Source);
        Assert.Equal(2, imports[0].PeopleImported);
    }

    [Fact]
    public async Task A_sweep_names_the_mapping_it_used_on_the_run_and_on_the_evidence()
    {
        using var harness = new SweepHarness(teamMappingImported: false);

        await harness.Importer.ImportAsync(TestTeamMapping.Csv(), "november-export.csv");
        await harness.SweepAsync();

        var run = await harness.Estate.GetCurrentRunAsync();

        Assert.Equal("november-export.csv", run!.TeamMappingSource);
        Assert.Equal(TestTeamMapping.MappedPeople, run.PeopleMapped);

        var snapshot = await harness.Database.RepositorySnapshots
            .AsNoTracking()
            .FirstAsync(candidate => candidate.OwnerTeamId != null, CancellationToken.None);

        Assert.Equal("november-export.csv", snapshot.OwnershipEvidence.MappingSource);
    }

    /// <remarks>
    /// The case the seed file is built to show: an approver nobody has mapped is counted and
    /// reported, never dropped. Dropping them would hand the repository to whichever minority of
    /// approvers happened to be in the file, with nothing on the page to say so.
    /// </remarks>
    [Fact]
    public async Task An_approver_outside_the_mapping_is_counted_rather_than_dropped()
    {
        using var harness = new SweepHarness();

        await harness.SweepAsync();

        var snapshot = await harness.Database.RepositorySnapshots
            .AsNoTracking()
            .FirstAsync(
                candidate => candidate.Name == "payments-api", CancellationToken.None);

        Assert.Equal("Payments Platform", snapshot.OwnerTeamName);
        Assert.Equal(3, snapshot.OwnershipEvidence.ApprovalsConsidered);
        Assert.Equal(1, snapshot.OwnershipEvidence.ApprovalsUnresolved);
    }
}
