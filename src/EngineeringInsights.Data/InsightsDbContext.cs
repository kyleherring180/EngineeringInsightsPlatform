using EngineeringInsights.Model.Collection;
using EngineeringInsights.Model.Identity;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EngineeringInsights.Data;

/// <summary>
/// The snapshot store.
/// </summary>
/// <remarks>
/// The runs, the per-run snapshots, the human overrides, and the imported user-to-team mapping
/// (teams, users and the imports they arrived in). SQLite because the whole point of the MVP is
/// that it clones and runs with nothing but the .NET SDK.
/// </remarks>
public sealed class InsightsDbContext(DbContextOptions<InsightsDbContext> options)
    : DbContext(options)
{
    public DbSet<CollectionRun> CollectionRuns => Set<CollectionRun>();

    public DbSet<RepositorySnapshot> RepositorySnapshots => Set<RepositorySnapshot>();

    public DbSet<OwnershipOverride> OwnershipOverrides => Set<OwnershipOverride>();

    public DbSet<MappedTeam> Teams => Set<MappedTeam>();

    public DbSet<MappedPerson> Users => Set<MappedPerson>();

    /// <summary>
    /// One row per accepted CSV import.
    /// </summary>
    /// <remarks>
    /// Kept so a snapshot can name the mapping behind its owner. The mapping itself is mutable —
    /// people change teams — so without a record of the imports, an old run's ownership could
    /// never be explained again, which would undercut the reason snapshots exist at all.
    /// </remarks>
    public DbSet<TeamMappingImport> TeamMappingImports => Set<TeamMappingImport>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // SQLite cannot order by DateTimeOffset, and every query here is "most recent first".
        // Converting globally keeps the domain in DateTimeOffset rather than letting a storage
        // limitation leak into the model as a long.
        builder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();

        base.ConfigureConventions(builder);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(InsightsDbContext).Assembly);

        base.OnModelCreating(builder);
    }
}
