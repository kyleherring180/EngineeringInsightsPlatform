using EngineeringInsights.Data.Conversions;
using EngineeringInsights.Model.Environments;
using EngineeringInsights.Model.Ownership;
using EngineeringInsights.Model.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringInsights.Data.Configurations;

internal sealed class RepositorySnapshotConfiguration : IEntityTypeConfiguration<RepositorySnapshot>
{
    public void Configure(EntityTypeBuilder<RepositorySnapshot> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("RepositorySnapshots");

        // The natural key says what a snapshot is: one repository, as seen in one run. Re-running
        // collection adds rows rather than overwriting them, which is what makes a past verdict
        // reproducible.
        builder.HasKey(snapshot => new { snapshot.CollectionRunId, snapshot.RepositoryId });

        builder.Property(snapshot => snapshot.Name).IsRequired().HasMaxLength(256);
        builder.Property(snapshot => snapshot.Project).IsRequired().HasMaxLength(256);
        builder.Property(snapshot => snapshot.DefaultBranch).HasMaxLength(256);
        builder.Property(snapshot => snapshot.OwnerTeamName).HasMaxLength(256);

        builder.Property(snapshot => snapshot.MaintenanceStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        // Filtered on, so it is a column.
        builder.Property(snapshot => snapshot.MaintenanceStatus).IsRequired();

        // Only ever displayed, so JSON (see JsonConverter).
        builder.Property(snapshot => snapshot.MaintenanceEvidence)
            .HasConversion(new JsonConverter<MaintenanceEvidence>(), new JsonComparer<MaintenanceEvidence>())
            .IsRequired();

        builder.Property(snapshot => snapshot.OwnershipEvidence)
            .HasConversion(new JsonConverter<OwnershipEvidence>(), new JsonComparer<OwnershipEvidence>())
            .IsRequired();

        builder.Property(snapshot => snapshot.ProductionEvidence)
            .HasConversion(new JsonConverter<ProductionEvidence>(), new JsonComparer<ProductionEvidence>())
            .IsRequired();

        builder.HasIndex(snapshot => new { snapshot.CollectionRunId, snapshot.MaintenanceStatus });
        builder.HasIndex(snapshot => new { snapshot.CollectionRunId, snapshot.OwnerTeamId });
    }
}
