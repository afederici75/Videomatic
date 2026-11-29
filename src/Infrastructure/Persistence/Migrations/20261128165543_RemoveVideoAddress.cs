using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128165543_RemoveVideoAddress : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Address",
            table: "Videos");

        // The state that covered the whole Import is now the one before its first step.
        migrationBuilder.Sql("""UPDATE "Videos" SET "State" = 'Submitted' WHERE "State" = 'Importing'""");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Address",
            table: "Videos",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.Sql("""UPDATE "Videos" SET "State" = 'Importing' WHERE "State" = 'Submitted'""");
    }
}
