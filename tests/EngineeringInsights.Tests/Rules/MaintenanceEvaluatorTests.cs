using EngineeringInsights.Model.Repositories;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Tests.Support;

namespace EngineeringInsights.Tests.Rules;

public sealed class MaintenanceEvaluatorTests
{
    private static readonly InsightsRules Rules = InsightsRules.Default;

    [Fact]
    public void A_commit_inside_the_window_is_Active()
    {
        var (status, evidence) = MaintenanceEvaluator.Evaluate(
            Collected.Repository(Collected.CommitsAt(10)), Rules, Collected.AsOf);

        Assert.Equal(MaintenanceStatus.Active, status);
        Assert.Equal(1, evidence.CommitsInWindow);
        Assert.Equal(10, evidence.DaysSinceLastCommit);
    }

    [Fact]
    public void Commits_only_outside_the_window_are_Dormant()
    {
        var (status, evidence) = MaintenanceEvaluator.Evaluate(
            Collected.Repository(Collected.CommitsAt(120, 400)), Rules, Collected.AsOf);

        Assert.Equal(MaintenanceStatus.Dormant, status);
        Assert.Equal(0, evidence.CommitsInWindow);

        // The verdict is Dormant but the evidence still carries the last commit, because "dormant
        // since when" is the first thing anyone will ask.
        Assert.Equal(120, evidence.DaysSinceLastCommit);
    }

    /// <remarks>
    /// The most important test in the project. If collection fails and we default to Dormant, we
    /// tell a team their critical service is abandoned because something timed out on our side.
    /// </remarks>
    [Fact]
    public void A_failed_collection_is_Unknown_and_never_Dormant()
    {
        var (status, evidence) = MaintenanceEvaluator.Evaluate(
            Collected.Repository(collectionSucceeded: false), Rules, Collected.AsOf);

        Assert.Equal(MaintenanceStatus.Unknown, status);
        Assert.NotEqual(MaintenanceStatus.Dormant, status);
        Assert.False(evidence.CollectionSucceeded);
    }

    [Fact]
    public void A_repository_with_no_commits_at_all_is_Unknown_not_Dormant()
    {
        // Dormant implies it was once active and has been let go. An empty repository is a
        // different story and deserves a different answer.
        var (status, evidence) = MaintenanceEvaluator.Evaluate(
            Collected.Repository(), Rules, Collected.AsOf);

        Assert.Equal(MaintenanceStatus.Unknown, status);
        Assert.True(evidence.CollectionSucceeded);
        Assert.False(evidence.HasAnyCommits);
    }

    [Fact]
    public void The_window_is_configuration_so_tightening_it_moves_a_verdict()
    {
        var repository = Collected.Repository(Collected.CommitsAt(100));

        var lenient = MaintenanceEvaluator.Evaluate(
            repository, Rules with { ActivityWindowDays = 180 }, Collected.AsOf);

        var strict = MaintenanceEvaluator.Evaluate(repository, Rules, Collected.AsOf);

        Assert.Equal(MaintenanceStatus.Active, lenient.Status);
        Assert.Equal(MaintenanceStatus.Dormant, strict.Status);
    }

    [Fact]
    public void Distinct_authors_are_counted_from_inside_the_window_only()
    {
        var repository = Collected.Repository(
        [
            .. Collected.CommitsBy("a@example-bank.test", 5, 20),
            .. Collected.CommitsBy("b@example-bank.test", 30),
            .. Collected.CommitsBy("c@example-bank.test", 200)
        ]);

        var (_, evidence) = MaintenanceEvaluator.Evaluate(repository, Rules, Collected.AsOf);

        Assert.Equal(3, evidence.CommitsInWindow);
        Assert.Equal(2, evidence.DistinctAuthorsInWindow);
    }
}
