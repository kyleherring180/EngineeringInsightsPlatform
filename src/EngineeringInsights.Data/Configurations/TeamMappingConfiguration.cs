using EngineeringInsights.Model.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EngineeringInsights.Data.Configurations;

internal sealed class MappedTeamConfiguration : IEntityTypeConfiguration<MappedTeam>
{
    public void Configure(EntityTypeBuilder<MappedTeam> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Teams");
        builder.HasKey(team => team.Id);

        builder.Property(team => team.Name).IsRequired().HasMaxLength(256);
        builder.HasIndex(team => team.Name).IsUnique();
    }
}

internal sealed class MappedPersonConfiguration : IEntityTypeConfiguration<MappedPerson>
{
    public void Configure(EntityTypeBuilder<MappedPerson> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Users");

        // The email is the key because it is the join back to an Azure DevOps approval. A surrogate
        // id would add a column and change nothing: two rows with the same address are the same
        // person however they are numbered.
        builder.HasKey(person => person.Email);

        builder.Property(person => person.Email).HasMaxLength(320);
        builder.Property(person => person.DisplayName).IsRequired().HasMaxLength(256);

        builder.HasIndex(person => person.TeamId);
    }
}

internal sealed class TeamMappingImportConfiguration : IEntityTypeConfiguration<TeamMappingImport>
{
    public void Configure(EntityTypeBuilder<TeamMappingImport> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("TeamMappingImports");
        builder.HasKey(import => import.Id);

        builder.Property(import => import.Source).IsRequired().HasMaxLength(256);
        builder.HasIndex(import => import.ImportedAt);
    }
}
