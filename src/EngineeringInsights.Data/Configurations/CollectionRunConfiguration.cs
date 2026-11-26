using EngineeringInsights.Model.Collection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringInsights.Data.Configurations;

internal sealed class CollectionRunConfiguration : IEntityTypeConfiguration<CollectionRun>
{
    public void Configure(EntityTypeBuilder<CollectionRun> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("CollectionRuns");
        builder.HasKey(run => run.Id);

        // Stored as text rather than an integer so the database is readable without the code that
        // wrote it, which matters for something whose purpose is auditability.
        builder.Property(run => run.DataSource).HasConversion<string>().HasMaxLength(32);

        builder.Property(run => run.StartedAt).IsRequired();

        // Every query asks for the most recent completed run.
        builder.HasIndex(run => run.StartedAt);
    }
}
