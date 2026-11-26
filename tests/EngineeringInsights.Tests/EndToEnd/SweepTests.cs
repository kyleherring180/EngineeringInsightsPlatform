using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Repositories;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace EngineeringInsights.Tests.EndToEnd;

/// <summary>
/// The whole pipeline over the mock transports: real client, real paging, real rules, real storage.
/// </summary>
public sealed class SweepTests
{
    [Fact]
    public async Task A_sweep_collects_the_whole_mock_estate()
    {
        using var harness = new SweepHarness();

        var result = await harness.SweepAsync();

        Assert.Equal(4, result.ProjectsSwept);
        Assert.Equal(13, result.RepositoriesCollected);
        Assert.Equal(TestTeamMapping.MappedPeople, result.PeopleMapped);
        Assert.True(result.TeamMappingAvailable);

        // Paging is set to two records a page in the mock, so collecting thirteen repositories
        // across four projects only works if the continuation token is actually followed.
        Assert.Equal(
            result.RepositoriesCollected,
            await harness.Database.RepositorySnapshots.CountAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("payments-api", MaintenanceStatus.Active)]
    [InlineData("corebanking-accounts", MaintenanceStatus.Active)]
    // Commits, but all of them outside the 90-day window.
    [InlineData("payments-ledger", MaintenanceStatus.Dormant)]
    [InlineData("data-legacy-reports", MaintenanceStatus.Dormant)]
    // Never committed to. Dormant would imply it was once active and has been let go.
    [InlineData("payments-sandbox", MaintenanceStatus.Unknown)]
    // Collection failed. This is the one that must never read as Dormant.
    [InlineData("data-ml-experiments", MaintenanceStatus.Unknown)]
    public async Task A_named_repository_reaches_a_named_status(string name, MaintenanceStatus expected)
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, name);

        Assert.Equal(expected, snapshot.MaintenanceStatus);
    }

    /// <remarks>
    /// The headline row of the whole MVP: live, dormant, and nobody accountable for it. If this
    /// test passes, the platform is doing the single most useful thing it was built to do.
    /// </remarks>
    [Fact]
    public async Task A_dormant_production_repository_with_no_owner_is_visible()
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, "corebanking-cobol-bridge");

        Assert.Equal(MaintenanceStatus.Dormant, snapshot.MaintenanceStatus);
        Assert.Equal(ProductionReach.ReachesProduction, snapshot.ProductionEvidence.Reach);
        Assert.Null(snapshot.OwnerTeamId);
        Assert.Equal(OwnerSource.None, snapshot.OwnershipEvidence.Source);
    }

    /// <remarks>
    /// The flaw the different windows exist to avoid. This repository has nothing inside the
    /// 90-day activity window, so if ownership used the same window it would be unowned — and the
    /// platform would have nobody to tell about its most important finding.
    /// </remarks>
    [Fact]
    public async Task A_dormant_repository_still_names_its_owner()
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, "payments-ledger");

        Assert.Equal(MaintenanceStatus.Dormant, snapshot.MaintenanceStatus);
        Assert.Equal(0, snapshot.MaintenanceEvidence.CommitsInWindow);
        Assert.Equal("Payments Platform", snapshot.OwnerTeamName);
        Assert.Equal(OwnerSource.InferredFromApprovals, snapshot.OwnershipEvidence.Source);
    }

    [Fact]
    public async Task An_undeclared_environment_is_reported_rather_than_guessed_at()
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, "corebanking-statements");

        Assert.Equal(1, snapshot.ProductionEvidence.UndeclaredCount);
        Assert.Contains(
            snapshot.ProductionEvidence.Environments,
            environment => environment.Name == "emea-2"
                && environment.Criticality == EnvironmentCriticality.Undeclared);
    }

    [Fact]
    public async Task A_repository_with_no_pipeline_environment_is_not_called_non_production()
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, "platform-pipeline-templates");

        Assert.Equal(ProductionReach.NoEnvironmentFound, snapshot.ProductionEvidence.Reach);
        Assert.NotEqual(ProductionReach.DoesNotReachProduction, snapshot.ProductionEvidence.Reach);
    }

    [Fact]
    public async Task Split_approvals_publish_both_teams()
    {
        using var harness = new SweepHarness();
        await harness.SweepAsync();

        var snapshot = await Snapshot(harness, "shared-contracts");

        // Two teams approve this repository equally often. One wins, by most recent approval, but
        // both are published so a reader can see the call was close and correct it if it is wrong.
        Assert.Equal(2, snapshot.OwnershipEvidence.ByTeam.Count);
        Assert.Equal(4, snapshot.OwnershipEvidence.ApprovalsConsidered);
        Assert.NotNull(snapshot.OwnerTeamName);
    }

    /// <remarks>
    /// Before anybody has imported a mapping there is nothing to resolve an approver to, so
    /// ownership is unknown and every maintenance verdict is unchanged — they rest on commits and
    /// need no mapping at all.
    /// </remarks>
    [Fact]
    public async Task Without_a_mapping_ownership_degrades_and_maintenance_does_not()
    {
        using var mapped = new SweepHarness();
        using var degraded = new SweepHarness(teamMappingImported: false);

        await mapped.SweepAsync();
        var result = await degraded.SweepAsync();

        Assert.False(result.TeamMappingAvailable);
        Assert.Equal(13, result.RepositoriesCollected);

        var mappedStatuses = await Statuses(mapped);
        var degradedStatuses = await Statuses(degraded);

        Assert.Equal(mappedStatuses, degradedStatuses);

        var snapshots = await degraded.Database.RepositorySnapshots
            .AsNoTracking()
            .ToListAsync(CancellationToken.None);

        Assert.All(snapshots, snapshot => Assert.Null(snapshot.OwnerTeamId));

        // Unavailable, not unowned. Reporting the whole estate as unowned would manufacture a
        // finding for every repository out of a file nobody has uploaded yet.
        Assert.Contains(
            snapshots,
            snapshot => snapshot.OwnershipEvidence.Source == OwnerSource.MappingUnavailable);
    }

    [Fact]
    public async Task A_second_sweep_adds_a_snapshot_rather_than_overwriting_the_first()
    {
        // This is what snapshots are for. Without history there is no way to tell whether a rule
        // change improved the answers or merely changed them.
        using var harness = new SweepHarness();

        var first = await harness.SweepAsync();
        var second = await harness.SweepAsync();

        Assert.NotEqual(first.CollectionRunId, second.CollectionRunId);

        var history = await harness.Estate.GetHistoryAsync(
            harness.RepositoryId("payments-api"), cancellationToken: CancellationToken.None);

        Assert.Equal(2, history.Count);
    }

    [Fact]
    public async Task Tightening_the_window_moves_a_verdict_on_the_next_sweep()
    {
        using var lenient = new SweepHarness(
            rules: InsightsRules.Default with { ActivityWindowDays = 365 });

        using var strict = new SweepHarness();

        await lenient.SweepAsync();
        await strict.SweepAsync();

        // data-legacy-reports last saw a commit 210 days ago: active under a year, dormant under
        // ninety days. The threshold is configuration, so this is a settings change and not a code
        // change.
        Assert.Equal(
            MaintenanceStatus.Active,
            (await Snapshot(lenient, "data-legacy-reports")).MaintenanceStatus);

        Assert.Equal(
            MaintenanceStatus.Dormant,
            (await Snapshot(strict, "data-legacy-reports")).MaintenanceStatus);
    }

    [Fact]
    public async Task An_incomplete_run_is_never_served_as_the_current_estate()
    {
        using var harness = new SweepHarness();

        Assert.Null(await harness.Estate.GetCurrentRunAsync(CancellationToken.None));

        await harness.SweepAsync();

        var run = await harness.Estate.GetCurrentRunAsync(CancellationToken.None);

        Assert.NotNull(run);
        Assert.True(run.IsComplete);
    }

    private static async Task<RepositorySnapshot> Snapshot(SweepHarness harness, string name) =>
        await harness.Database.RepositorySnapshots
            .AsNoTracking()
            .OrderByDescending(snapshot => snapshot.ObservedAt)
            .FirstAsync(snapshot => snapshot.Name == name, CancellationToken.None);

    private static async Task<Dictionary<MaintenanceStatus, int>> Statuses(SweepHarness harness) =>
        (await harness.Database.RepositorySnapshots
            .AsNoTracking()
            .ToListAsync(CancellationToken.None))
        .GroupBy(snapshot => snapshot.MaintenanceStatus)
        .ToDictionary(group => group.Key, group => group.Count());
}
