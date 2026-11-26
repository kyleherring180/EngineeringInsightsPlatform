namespace EngineeringInsights.Model.Collection;

/// <summary>Where the data came from. Shown on every page so a demo cannot be mistaken for live data.</summary>
public enum DataSource
{
    Mock = 0,
    AzureDevOps = 1
}

/// <summary>
/// One scheduled sweep. Snapshots are written against a run so a result can be reproduced.
/// </summary>
public sealed class CollectionRun
{
    private CollectionRun() { }

    public CollectionRun(Guid id, DataSource dataSource, DateTimeOffset startedAt)
    {
        Id = id;
        DataSource = dataSource;
        StartedAt = startedAt;
    }

    public Guid Id { get; private set; }

    public DataSource DataSource { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int RepositoriesCollected { get; private set; }

    public int RepositoriesFailed { get; private set; }

    /// <summary>How many people the mapping held when this run was judged against it.</summary>
    public int PeopleMapped { get; private set; }

    /// <summary>The file the user-to-team mapping came from, or null if none was imported.</summary>
    /// <remarks>
    /// Recorded on the run rather than worked out again on read. The mapping is mutable — people
    /// change teams and a new file arrives — so a run that cannot say which mapping it used is a
    /// run whose ownership can never be explained again.
    /// </remarks>
    public string? TeamMappingSource { get; private set; }

    public DateTimeOffset? TeamMappingImportedAt { get; private set; }

    /// <summary>
    /// An incomplete run is never served as the current view.
    /// </summary>
    /// <remarks>
    /// A half-collected estate reads as an estate full of dormant repositories, which is the single
    /// most misleading thing this platform could show.
    /// </remarks>
    public bool IsComplete => CompletedAt is not null;

    /// <summary>Records which mapping this run resolved its approvers against.</summary>
    public void UseTeamMapping(int peopleMapped, string? source, DateTimeOffset? importedAt)
    {
        PeopleMapped = peopleMapped;
        TeamMappingSource = source;
        TeamMappingImportedAt = importedAt;
    }

    public void Complete(DateTimeOffset at, int collected, int failed)
    {
        CompletedAt = at;
        RepositoriesCollected = collected;
        RepositoriesFailed = failed;
    }
}
