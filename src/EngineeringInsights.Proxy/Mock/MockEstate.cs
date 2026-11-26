namespace EngineeringInsights.Proxy.Mock;

public sealed record MockPerson(string Email, string Name);

public sealed record MockTeam(Guid Id, string Name, IReadOnlyList<MockPerson> Members);

public sealed record MockRepository(
    Guid Id,
    string Name,
    string Project,
    bool IsDisabled,
    /// <summary>Days before "now" that commits were made.</summary>
    IReadOnlyList<int> CommitDaysAgo,
    /// <summary>Approvals as (team index, days ago).</summary>
    IReadOnlyList<(int TeamIndex, int DaysAgo)> Approvals,
    IReadOnlyList<string> Environments,
    /// <summary>When true the mock returns a 500 for this repository's commits.</summary>
    bool FailsCollection = false);

/// <summary>
/// A deterministic fake organisation.
/// </summary>
/// <remarks>
/// <para>
/// Thirteen repositories across four projects, chosen so that every state the rules can produce is
/// reachable and visible in the UI. A state nobody has ever seen rendered is a state that is wrong
/// in production.
/// </para>
/// <para>
/// The teams here only decide who approves what. Who belongs to which team is no longer read from
/// a directory at all: it is imported from <c>seed/team-mapping.csv</c>, which deliberately leaves
/// two of these people out so that approvers nobody has mapped show up on the page.
/// </para>
/// <para>
/// Fixed seeds and fixed day offsets, so the same input always gives the same page — a demo that
/// changes under you is not a demo you can discuss in an interview.
/// </para>
/// </remarks>
public static class MockEstate
{
    public static readonly DateTimeOffset AsOf = new(2026, 11, 25, 9, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<MockTeam> Teams { get; } =
    [
        Team(1, "Payments Platform", "ana.silva", "ben.okafor", "chloe.dubois"),
        Team(2, "Core Banking", "dirk.visser", "elena.rossi", "farid.haddad"),
        Team(3, "Platform Engineering", "gita.patel", "hans.mueller"),
        Team(4, "Data Insights", "iris.jansen", "jonas.berg")
    ];

    public static IReadOnlyList<MockRepository> Repositories { get; } =
    [
        // Healthy and in production: the boring majority, and the baseline everything else reads against.
        Repo(1, "payments-api", "Payments", [2, 9, 15, 40], [(0, 3), (0, 11), (0, 30)], ["prod", "dev"]),

        // Dormant but still deploying to production, with a known owner. The most useful row on the
        // page: somebody is accountable and nobody has touched it in over a year.
        Repo(2, "payments-ledger", "Payments", [400, 520], [(0, 395), (0, 410)], ["prod"]),

        // Never used. Unknown rather than Dormant, because Dormant implies it was once active.
        Repo(3, "payments-sandbox", "Payments", [], [], []),

        Repo(4, "corebanking-accounts", "Core Banking", [1, 20, 60], [(1, 5), (1, 25)], ["dev", "test"]),

        // The headline finding: in production, dormant, and nobody to tell.
        Repo(5, "corebanking-cobol-bridge", "Core Banking", [300, 700], [], ["prod"]),

        // Deploys somewhere nobody has named. Reported as undeclared rather than guessed at.
        Repo(6, "corebanking-statements", "Core Banking", [12, 50], [(1, 14)], ["emea-2", "dev"]),

        // Active, owned, and no pipeline environment at all — absence of evidence, not a negative.
        Repo(7, "platform-pipeline-templates", "Platform", [5, 30], [(2, 8)], []),

        Repo(8, "platform-dotnet-libs", "Platform", [18, 45, 80], [(2, 20), (2, 60)], ["dev"]),

        Repo(9, "data-warehouse-dbt", "Data", [4, 11, 33], [(3, 6), (3, 18)], ["production", "staging"]),

        // "pre-prod" contains "prod" and is not production. The row that proves the ordering.
        Repo(10, "data-legacy-reports", "Data", [210, 400], [(3, 220)], ["pre-prod"]),

        // Approvals split between two teams. The distribution is shown rather than hidden behind
        // a single owner line, so a reader can see the inference is close and correct it.
        Repo(11, "shared-contracts", "Platform", [7, 25], [(2, 9), (2, 21), (1, 10), (1, 12)], ["prod"]),

        // Archived on the platform. Collected successfully, so the evidence says so explicitly.
        Repo(12, "corebanking-legacy-forms", "Core Banking", [600], [(1, 590)], [], isDisabled: true),

        // Collection fails for this one, on purpose. It must report Unknown, not Dormant.
        Repo(13, "data-ml-experiments", "Data", [8, 22], [(3, 10)], ["dev"], failsCollection: true)
    ];

    public static IReadOnlyList<string> Projects { get; } =
        [.. Repositories.Select(repository => repository.Project).Distinct()];

    private static MockTeam Team(int ordinal, string name, params string[] handles) =>
        new(Id(TeamKind, ordinal),
            name,
            [.. handles.Select(handle => new MockPerson(
                $"{handle}@example-bank.test",
                string.Join(' ', handle.Split('.').Select(part =>
                    char.ToUpperInvariant(part[0]) + part[1..]))))]);

    private static MockRepository Repo(
        int ordinal,
        string name,
        string project,
        IReadOnlyList<int> commitDaysAgo,
        IReadOnlyList<(int, int)> approvals,
        IReadOnlyList<string> environments,
        bool isDisabled = false,
        bool failsCollection = false) =>
        new(Id(RepositoryKind, ordinal), name, project, isDisabled, commitDaysAgo, approvals,
            environments, failsCollection);

    private const int TeamKind = 1;
    private const int RepositoryKind = 2;

    /// <summary>
    /// Stable identifiers, so the same repository has the same id on every run.
    /// </summary>
    /// <remarks>
    /// Deterministic rather than random: a demo whose ids change on restart cannot be bookmarked,
    /// and a test cannot name the row it is asserting about.
    /// </remarks>
    private static Guid Id(int kind, int ordinal) =>
        new(ordinal, (short)kind, 0x4000, 0, 0, 0, 0, 0, 0, 0, 0);
}
