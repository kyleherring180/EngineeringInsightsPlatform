namespace EngineeringInsights.Model.Ownership;

/// <summary>
/// A human telling the platform who really owns a repository.
/// </summary>
/// <remarks>
/// <para>
/// This takes precedence over everything inferred, which is the point: the inference will be wrong
/// sometimes, and the correction has to win or nobody will bother using it twice.
/// </para>
/// <para>
/// It is also the instrument that measures the inference. If people keep correcting the same team
/// in the same direction, that is the rule being wrong in a pattern rather than noise — which is
/// why the reason and the author are kept rather than just the answer.
/// </para>
/// </remarks>
public sealed class OwnershipOverride
{
    private OwnershipOverride() { }

    public OwnershipOverride(
        Guid id,
        Guid repositoryId,
        Guid teamId,
        string teamName,
        string declaredBy,
        string reason,
        DateTimeOffset declaredAt)
    {
        Id = id;
        RepositoryId = repositoryId;
        TeamId = teamId;
        TeamName = teamName;
        DeclaredBy = declaredBy;
        Reason = reason;
        DeclaredAt = declaredAt;
    }

    public Guid Id { get; private set; }

    public Guid RepositoryId { get; private set; }

    public Guid TeamId { get; private set; }

    public string TeamName { get; private set; } = string.Empty;

    public string DeclaredBy { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public DateTimeOffset DeclaredAt { get; private set; }
}
