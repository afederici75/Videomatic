using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261211223601_RemoveJobTraceParent : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "TraceParent",
            table: "Jobs");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TraceParent",
            table: "Jobs",
            type: "text",
            nullable: true);
    }
}
