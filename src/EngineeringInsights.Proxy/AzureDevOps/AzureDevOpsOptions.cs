namespace EngineeringInsights.Proxy.AzureDevOps;

public sealed record AzureDevOpsOptions
{
    public string Organization { get; init; } = string.Empty;

    public string? PersonalAccessToken { get; init; }

    public string ApiVersion { get; init; } = "7.1";

    /// <summary>
    /// How far back commits are fetched.
    /// </summary>
    /// <remarks>
    /// Wider than the 90-day activity window on purpose: the evidence shows "last commit 412 days
    /// ago", which needs history the window itself does not cover.
    /// </remarks>
    public int CommitLookbackDays { get; init; } = 730;

    /// <summary>How many recent pull requests to read approvals from.</summary>
    public int PullRequestSampleSize { get; init; } = 50;
}
