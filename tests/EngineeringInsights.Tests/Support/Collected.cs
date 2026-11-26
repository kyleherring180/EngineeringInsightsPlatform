using EngineeringInsights.Model.Inputs;

namespace EngineeringInsights.Tests.Support;

/// <summary>Builds collected repositories for the rule tests, so each test shows only what it varies.</summary>
internal static class Collected
{
    internal static readonly DateTimeOffset AsOf = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    internal static readonly Guid RepositoryId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    internal static CollectedRepository Repository(
        IReadOnlyList<CollectedCommit>? commits = null,
        IReadOnlyList<CollectedApproval>? approvals = null,
        IReadOnlyList<CollectedEnvironment>? environments = null,
        bool isDisabled = false,
        bool collectionSucceeded = true) =>
        new(RepositoryId,
            "payments-api",
            "Payments",
            "refs/heads/main",
            isDisabled,
            collectionSucceeded,
            commits ?? [],
            approvals ?? [],
            environments ?? []);

    /// <summary>Commits at the given number of days before <see cref="AsOf"/>.</summary>
    internal static IReadOnlyList<CollectedCommit> CommitsAt(params int[] daysAgo) =>
        [.. daysAgo.Select((days, index) => new CollectedCommit(
            Sha: index.ToString("x40", System.Globalization.CultureInfo.InvariantCulture),
            AuthorEmail: $"dev{index}@example-bank.test",
            AuthoredAt: AsOf.AddDays(-days)))];

    internal static IReadOnlyList<CollectedCommit> CommitsBy(string email, params int[] daysAgo) =>
        [.. daysAgo.Select((days, index) => new CollectedCommit(
            Sha: (index + 100).ToString("x40", System.Globalization.CultureInfo.InvariantCulture),
            AuthorEmail: email,
            AuthoredAt: AsOf.AddDays(-days)))];

    internal static CollectedApproval Approval(string email, int daysAgo, int pullRequestId = 1) =>
        new(pullRequestId, email, email, AsOf.AddDays(-daysAgo));

    internal static IReadOnlyList<CollectedEnvironment> Environments(params string[] names) =>
        [.. names.Select((name, index) => new CollectedEnvironment(index + 1, name))];
}
