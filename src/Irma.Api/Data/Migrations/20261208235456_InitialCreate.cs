using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace Irma.Api.Data.Migrations;

/// <inheritdoc />
public partial class InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Events",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                StartsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                EndsAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Location = table.Column<Point>(type: "geography", nullable: false),
                LocationLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                RadiusMiles = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                CreatedByObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Events", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "People",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EntraObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                Status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                Location = table.Column<Point>(type: "geography", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_People", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "StatusChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PreviousStatus = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                NewStatus = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ChangedByObjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ChangedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatusChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_StatusChanges_People_PersonId",
                    column: x => x.PersonId,
                    principalTable: "People",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Events_StartsAt_EndsAt",
            table: "Events",
            columns: new[] { "StartsAt", "EndsAt" });

        migrationBuilder.CreateIndex(
            name: "IX_People_Email",
            table: "People",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_People_EntraObjectId",
            table: "People",
            column: "EntraObjectId",
            unique: true,
            filter: "[EntraObjectId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_People_Status",
            table: "People",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_StatusChanges_ChangedAt",
            table: "StatusChanges",
            column: "ChangedAt");

        migrationBuilder.CreateIndex(
            name: "IX_StatusChanges_PersonId_ChangedAt",
            table: "StatusChanges",
            columns: new[] { "PersonId", "ChangedAt" },
            descending: new[] { false, true });

        // EF Core cannot declare spatial indexes; this one speeds up the proximity query.
        migrationBuilder.Sql("CREATE SPATIAL INDEX [SIX_People_Location] ON [People] ([Location]);");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Events");

        migrationBuilder.DropTable(
            name: "StatusChanges");

        migrationBuilder.DropTable(
            name: "People");
    }
}
