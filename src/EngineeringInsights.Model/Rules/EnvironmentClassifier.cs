using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Inputs;

namespace EngineeringInsights.Model.Rules;

/// <summary>
/// Classifies deployment environments by name.
/// </summary>
/// <remarks>
/// A keyword match is a weak rule and it will miss things: an environment called "blue" or
/// "emea-2" will not match, so a repository that genuinely reaches production can be missed. The
/// mitigation is not a cleverer guess, it is reporting the gap — an unmatched name becomes
/// Undeclared and is shown, rather than being quietly filed as non-production.
/// </remarks>
public static class EnvironmentClassifier
{
    public static ProductionEvidence Evaluate(CollectedRepository repository, InsightsRules rules)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(rules);

        if (!repository.CollectionSucceeded)
        {
            return ProductionEvidence.Unknown;
        }

        var findings = repository.Environments
            .Select(environment => new EnvironmentFinding(
                environment.Id, environment.Name, Classify(environment.Name, rules)))
            .OrderBy(environment => environment.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (findings.Count == 0)
        {
            return new ProductionEvidence(ProductionReach.NoEnvironmentFound, findings);
        }

        var reach = findings.Any(environment =>
            environment.Criticality == EnvironmentCriticality.Production)
            ? ProductionReach.ReachesProduction
            : ProductionReach.DoesNotReachProduction;

        return new ProductionEvidence(reach, findings);
    }

    private static EnvironmentCriticality Classify(string name, InsightsRules rules)
    {
        // Non-production is checked first on purpose: "pre-prod" contains "prod" and is not
        // production, and getting that backwards would be the most embarrassing kind of wrong.
        if (rules.NonProductionNameFragments.Any(fragment =>
            name.Contains(fragment, StringComparison.OrdinalIgnoreCase)))
        {
            return EnvironmentCriticality.NonProduction;
        }

        return rules.ProductionNameFragments.Any(fragment =>
            name.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            ? EnvironmentCriticality.Production
            : EnvironmentCriticality.Undeclared;
    }
}
