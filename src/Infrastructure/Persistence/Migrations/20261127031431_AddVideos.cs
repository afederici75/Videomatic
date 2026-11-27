using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261127031431_AddVideos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Videos",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Address = table.Column<string>(type: "text", nullable: false),
                State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ProviderVideoId_Provider = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                ProviderVideoId_Value = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Videos", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Videos_ProviderVideoId_Provider_ProviderVideoId_Value",
            table: "Videos",
            columns: new[] { "ProviderVideoId_Provider", "ProviderVideoId_Value" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Videos");
    }
}
