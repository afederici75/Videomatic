using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129201350_AddVideoVersion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "Videos",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Version",
            table: "Videos");
    }
}
