using EngineeringInsights.Model.Ownership;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringInsights.Data.Configurations;

internal sealed class OwnershipOverrideConfiguration : IEntityTypeConfiguration<OwnershipOverride>
{
    public void Configure(EntityTypeBuilder<OwnershipOverride> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("OwnershipOverrides");
        builder.HasKey(declared => declared.Id);

        builder.Property(declared => declared.TeamName).IsRequired().HasMaxLength(256);
        builder.Property(declared => declared.DeclaredBy).IsRequired().HasMaxLength(320);
        builder.Property(declared => declared.Reason).IsRequired().HasMaxLength(1000);

        // Overrides belong to a repository, not to a run: a correction made today has to survive
        // tomorrow's sweep, or every correction would silently expire overnight. The latest one
        // per repository wins, so this index is the one the resolver uses.
        builder.HasIndex(declared => new { declared.RepositoryId, declared.DeclaredAt });
    }
}
