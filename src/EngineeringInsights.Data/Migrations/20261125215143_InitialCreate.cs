using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringInsights.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CollectionRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DataSource = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    StartedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    CompletedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    RepositoriesCollected = table.Column<int>(type: "INTEGER", nullable: false),
                    RepositoriesFailed = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CollectionRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OwnershipOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RepositoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeamId = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeamName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    DeclaredBy = table.Column<string>(type: "TEXT", maxLength: 320, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    DeclaredAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnershipOverrides", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RepositorySnapshots",
                columns: table => new
                {
                    CollectionRunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RepositoryId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    Project = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    DefaultBranch = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    ObservedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    MaintenanceStatus = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    MaintenanceEvidence = table.Column<string>(type: "TEXT", nullable: false),
                    OwnerTeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                    OwnerTeamName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    OwnershipEvidence = table.Column<string>(type: "TEXT", nullable: false),
                    ProductionEvidence = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RepositorySnapshots", x => new { x.CollectionRunId, x.RepositoryId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_CollectionRuns_StartedAt",
                table: "CollectionRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_OwnershipOverrides_RepositoryId_DeclaredAt",
                table: "OwnershipOverrides",
                columns: new[] { "RepositoryId", "DeclaredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RepositorySnapshots_CollectionRunId_MaintenanceStatus",
                table: "RepositorySnapshots",
                columns: new[] { "CollectionRunId", "MaintenanceStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_RepositorySnapshots_CollectionRunId_OwnerTeamId",
                table: "RepositorySnapshots",
                columns: new[] { "CollectionRunId", "OwnerTeamId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CollectionRuns");

            migrationBuilder.DropTable(
                name: "OwnershipOverrides");

            migrationBuilder.DropTable(
                name: "RepositorySnapshots");
        }
    }
}
