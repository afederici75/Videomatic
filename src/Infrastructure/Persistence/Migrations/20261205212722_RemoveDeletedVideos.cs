using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205212722_RemoveDeletedVideos : Migration
{
    /// <summary>A finished Delete now removes the Video, so the ones kept as Deleted go too, their Jobs with them.</summary>
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""DELETE FROM "Videos" WHERE "State" = 'Deleted';""");

    /// <summary>Nothing to put back: the removed rows are gone.</summary>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
