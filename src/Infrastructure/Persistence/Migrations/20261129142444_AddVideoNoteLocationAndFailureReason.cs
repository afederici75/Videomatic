using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129142444_AddVideoNoteLocationAndFailureReason : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "FailureReason",
            table: "Videos",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NoteLocation_Value",
            table: "Videos",
            type: "text",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "FailureReason",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "NoteLocation_Value",
            table: "Videos");
    }
}
