using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Rules;
using EngineeringInsights.Tests.Support;

namespace EngineeringInsights.Tests.Rules;

public sealed class EnvironmentClassifierTests
{
    private static readonly InsightsRules Rules = InsightsRules.Default;

    [Theory]
    [InlineData("prod", EnvironmentCriticality.Production)]
    [InlineData("Production", EnvironmentCriticality.Production)]
    [InlineData("prod-emea", EnvironmentCriticality.Production)]
    [InlineData("dev", EnvironmentCriticality.NonProduction)]
    [InlineData("staging", EnvironmentCriticality.NonProduction)]
    [InlineData("blue", EnvironmentCriticality.Undeclared)]
    [InlineData("emea-2", EnvironmentCriticality.Undeclared)]
    public void An_environment_is_classified_by_name(string name, EnvironmentCriticality expected)
    {
        var evidence = EnvironmentClassifier.Evaluate(
            Collected.Repository(environments: Collected.Environments(name)), Rules);

        Assert.Equal(expected, Assert.Single(evidence.Environments).Criticality);
    }

    /// <remarks>
    /// "pre-prod" contains "prod". Checking non-production first is what stops the most
    /// embarrassing possible mistake, which is calling a staging environment production.
    /// </remarks>
    [Theory]
    [InlineData("pre-prod")]
    [InlineData("prod-test")]
    public void A_non_production_name_wins_even_when_it_contains_prod(string name)
    {
        var evidence = EnvironmentClassifier.Evaluate(
            Collected.Repository(environments: Collected.Environments(name)), Rules);

        Assert.Equal(ProductionReach.DoesNotReachProduction, evidence.Reach);
    }

    /// <remarks>
    /// The distinction that matters most here. A repository released by hand, by a cron job or by
    /// anything outside Azure DevOps leaves no environment for us to read — and treating that
    /// silence as "does not reach production" would hide exactly the repositories worth finding.
    /// </remarks>
    [Fact]
    public void No_environments_found_is_not_the_same_as_not_reaching_production()
    {
        var evidence = EnvironmentClassifier.Evaluate(Collected.Repository(), Rules);

        Assert.Equal(ProductionReach.NoEnvironmentFound, evidence.Reach);
        Assert.NotEqual(ProductionReach.DoesNotReachProduction, evidence.Reach);
    }

    [Fact]
    public void A_failed_collection_leaves_production_reach_Unknown()
    {
        var evidence = EnvironmentClassifier.Evaluate(
            Collected.Repository(collectionSucceeded: false), Rules);

        Assert.Equal(ProductionReach.Unknown, evidence.Reach);
    }

    [Fact]
    public void Undeclared_environments_are_counted_so_the_gap_is_visible()
    {
        var evidence = EnvironmentClassifier.Evaluate(
            Collected.Repository(environments: Collected.Environments("prod", "blue", "emea-2")),
            Rules);

        Assert.Equal(ProductionReach.ReachesProduction, evidence.Reach);
        Assert.Equal(2, evidence.UndeclaredCount);
    }
}
