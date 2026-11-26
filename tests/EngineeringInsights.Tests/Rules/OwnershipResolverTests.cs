using EngineeringInsights.Model.Identity;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Tests.Support;

namespace EngineeringInsights.Tests.Rules;

public sealed class OwnershipResolverTests
{
    private static readonly InsightsRules Rules = InsightsRules.Default;

    private static readonly Guid Payments = Guid.Parse("22222222-0000-0000-0000-000000000001");
    private static readonly Guid CoreBanking = Guid.Parse("22222222-0000-0000-0000-000000000002");

    private static readonly TeamDirectory Directory = new(
    [
        new TeamMember("ana@example-bank.test", "Ana", Payments, "Payments Platform"),
        new TeamMember("ben@example-bank.test", "Ben", Payments, "Payments Platform"),
        new TeamMember("cara@example-bank.test", "Cara", CoreBanking, "Core Banking")
    ]);

    [Fact]
    public void The_team_of_the_most_frequent_approvers_wins()
    {
        var repository = Collected.Repository(approvals:
        [
            Collected.Approval("ana@example-bank.test", 5, 1),
            Collected.Approval("ben@example-bank.test", 9, 2),
            Collected.Approval("cara@example-bank.test", 12, 3)
        ]);

        var (teamId, teamName, evidence) =
            OwnershipResolver.Resolve(repository, Directory, declared: null, Rules);

        Assert.Equal(Payments, teamId);
        Assert.Equal("Payments Platform", teamName);
        Assert.Equal(OwnerSource.InferredFromApprovals, evidence.Source);
    }

    /// <remarks>
    /// The whole distribution is published, not just the winner. If approvals are genuinely split,
    /// the reader can see it and use the override — which a single "owner: Payments" line hides.
    /// </remarks>
    [Fact]
    public void The_full_distribution_is_published_not_just_the_winner()
    {
        var repository = Collected.Repository(approvals:
        [
            Collected.Approval("ana@example-bank.test", 5, 1),
            Collected.Approval("cara@example-bank.test", 6, 2),
            Collected.Approval("cara@example-bank.test", 7, 3)
        ]);

        var (teamId, _, evidence) =
            OwnershipResolver.Resolve(repository, Directory, declared: null, Rules);

        Assert.Equal(CoreBanking, teamId);
        Assert.Equal(2, evidence.ByTeam.Count);
        Assert.Equal(2, evidence.ByTeam[0].ApprovalCount);
        Assert.Equal(1, evidence.ByTeam[1].ApprovalCount);
    }

    /// <remarks>
    /// The flaw this rule exists to avoid. Ownership reads the last N approvals regardless of age,
    /// so a repository with no activity in the maintenance window still has an owner. If both used
    /// 90 days, every dormant repository would also be unowned — and the tool would fail on exactly
    /// the repositories it is most useful for.
    /// </remarks>
    [Fact]
    public void A_dormant_repository_still_has_an_owner()
    {
        var repository = Collected.Repository(
            commits: Collected.CommitsAt(400),
            approvals: [Collected.Approval("ana@example-bank.test", 380)]);

        var (teamId, _, evidence) =
            OwnershipResolver.Resolve(repository, Directory, declared: null, Rules);

        Assert.Equal(Payments, teamId);
        Assert.Equal(OwnerSource.InferredFromApprovals, evidence.Source);
    }

    [Fact]
    public void Only_the_most_recent_approvals_are_considered()
    {
        // Ten old approvals from Core Banking, then twenty recent ones from Payments. With a
        // sample of 20, Core Banking should fall out of range entirely.
        var approvals = new List<Model.Inputs.CollectedApproval>();

        for (var index = 0; index < 10; index++)
        {
            approvals.Add(Collected.Approval("cara@example-bank.test", 300 + index, index));
        }

        for (var index = 0; index < 20; index++)
        {
            approvals.Add(Collected.Approval("ana@example-bank.test", 10 + index, 100 + index));
        }

        var (teamId, _, evidence) = OwnershipResolver.Resolve(
            Collected.Repository(approvals: approvals), Directory, declared: null, Rules);

        Assert.Equal(Payments, teamId);
        Assert.Equal(20, evidence.ApprovalsConsidered);
        Assert.Single(evidence.ByTeam);
    }

    [Fact]
    public void A_human_override_beats_the_inference()
    {
        var repository = Collected.Repository(approvals:
            [Collected.Approval("ana@example-bank.test", 5)]);

        var declared = new OwnershipOverride(
            Guid.CreateVersion7(), Collected.RepositoryId, CoreBanking, "Core Banking",
            "architect@example-bank.test", "Transferred to us in the October reorganisation.",
            Collected.AsOf);

        var (teamId, teamName, evidence) =
            OwnershipResolver.Resolve(repository, Directory, declared, Rules);

        Assert.Equal(CoreBanking, teamId);
        Assert.Equal("Core Banking", teamName);
        Assert.Equal(OwnerSource.Declared, evidence.Source);

        // The reason is kept, because the rate and direction of corrections is how we find out the
        // inference is wrong in a pattern rather than just noisy.
        Assert.Equal("architect@example-bank.test", evidence.DeclaredBy);
        Assert.Contains("reorganisation", evidence.DeclaredReason);
    }

    [Fact]
    public void Approvers_the_mapping_does_not_know_are_counted_but_cannot_win()
    {
        // Bots, service accounts and contractors approve pull requests without appearing in the
        // imported mapping, as does anybody who joined since the last export.
        // Guessing a team for them would be worse than admitting we cannot place them.
        var repository = Collected.Repository(approvals:
        [
            Collected.Approval("build-service@example-bank.test", 1, 1),
            Collected.Approval("build-service@example-bank.test", 2, 2),
            Collected.Approval("build-service@example-bank.test", 3, 3),
            Collected.Approval("ana@example-bank.test", 4, 4)
        ]);

        var (teamId, _, evidence) =
            OwnershipResolver.Resolve(repository, Directory, declared: null, Rules);

        Assert.Equal(Payments, teamId);
        Assert.Equal(3, evidence.ApprovalsUnresolved);
        Assert.Single(evidence.ByTeam);
    }

    [Fact]
    public void No_approvals_means_no_owner()
    {
        var (teamId, teamName, evidence) =
            OwnershipResolver.Resolve(Collected.Repository(), Directory, declared: null, Rules);

        Assert.Null(teamId);
        Assert.Null(teamName);
        Assert.Equal(OwnerSource.None, evidence.Source);
    }

    /// <remarks>
    /// Without a mapping, an approver is just an email address. Reporting the whole estate as
    /// unowned would manufacture a finding for every repository out of one outage.
    /// </remarks>
    [Fact]
    public void Without_a_mapping_ownership_is_unavailable_rather_than_unowned()
    {
        var repository = Collected.Repository(approvals:
            [Collected.Approval("ana@example-bank.test", 5)]);

        var (teamId, _, evidence) =
            OwnershipResolver.Resolve(repository, TeamDirectory.Empty, declared: null, Rules);

        Assert.Null(teamId);
        Assert.Equal(OwnerSource.MappingUnavailable, evidence.Source);
        Assert.NotEqual(OwnerSource.None, evidence.Source);
    }

    [Fact]
    public void An_override_still_applies_when_no_mapping_has_been_imported()
    {
        // It has to: the override is the escape hatch for exactly this situation.
        var declared = new OwnershipOverride(
            Guid.CreateVersion7(), Collected.RepositoryId, Payments, "Payments Platform",
            "architect@example-bank.test", "Known owner.", Collected.AsOf);

        var (teamId, _, evidence) = OwnershipResolver.Resolve(
            Collected.Repository(), TeamDirectory.Empty, declared, Rules);

        Assert.Equal(Payments, teamId);
        Assert.Equal(OwnerSource.Declared, evidence.Source);
    }
}
