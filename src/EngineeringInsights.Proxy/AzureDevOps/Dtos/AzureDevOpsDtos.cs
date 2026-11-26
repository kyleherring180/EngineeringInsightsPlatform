using System.Text.Json.Serialization;

namespace EngineeringInsights.Proxy.AzureDevOps.Dtos;

/// <summary>
/// The wire shapes Azure DevOps returns.
/// </summary>
/// <remarks>
/// They stay inside the adapter. Nothing above <see cref="AzureDevOpsClient"/> sees one: the port
/// is stated in the application's own types, and turning these into those is this project's whole
/// job. An interface that handed these upwards would have made every consumer a client of Azure
/// DevOps' JSON.
/// </remarks>
internal sealed record ApiCollection<T>
{
    [JsonPropertyName("count")]
    public int Count { get; init; }

    [JsonPropertyName("value")]
    public IReadOnlyList<T> Value { get; init; } = [];
}

internal sealed record ProjectDto
{
    public Guid Id { get; init; }

    public string? Name { get; init; }
}

internal sealed record RepositoryDto
{
    public Guid Id { get; init; }

    public string? Name { get; init; }

    public string? DefaultBranch { get; init; }

    public bool IsDisabled { get; init; }

    public long Size { get; init; }

    public ProjectDto? Project { get; init; }
}

internal sealed record CommitAuthorDto
{
    public string? Email { get; init; }

    public string? Name { get; init; }

    public DateTimeOffset? Date { get; init; }
}

internal sealed record CommitDto
{
    public string? CommitId { get; init; }

    public CommitAuthorDto? Author { get; init; }
}

internal sealed record ReviewerDto
{
    public string? UniqueName { get; init; }

    public string? DisplayName { get; init; }

    /// <summary>10 is approved, 5 is approved with suggestions; anything lower is not an approval.</summary>
    public int Vote { get; init; }
}

internal sealed record PullRequestDto
{
    public int PullRequestId { get; init; }

    public DateTimeOffset? ClosedDate { get; init; }

    public IReadOnlyList<ReviewerDto>? Reviewers { get; init; }
}

internal sealed record BuildDefinitionDto
{
    public int Id { get; init; }

    public string? Name { get; init; }
}

internal sealed record EnvironmentDto
{
    public int Id { get; init; }

    public string? Name { get; init; }
}

/// <summary>Links a deployment to the pipeline that ran it, which is how an environment reaches a repository.</summary>
internal sealed record DeploymentRecordDto
{
    public int DefinitionId { get; init; }

    public string? Result { get; init; }

    public DateTimeOffset? FinishTime { get; init; }
}
