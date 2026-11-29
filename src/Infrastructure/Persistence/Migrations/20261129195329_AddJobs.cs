using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129195329_AddJobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Jobs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                EarliestStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LeaseUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                StartedOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                LastError = table.Column<string>(type: "text", nullable: true),
                VideoId = table.Column<int>(type: "integer", nullable: false),
                Progress_Message = table.Column<string>(type: "text", nullable: false),
                Progress_Percent = table.Column<int>(type: "integer", nullable: false),
                CreatedBy = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Jobs", x => x.Id);
                table.ForeignKey(
                    name: "FK_Jobs_Videos_VideoId",
                    column: x => x.VideoId,
                    principalTable: "Videos",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Jobs_Kind",
            table: "Jobs",
            column: "Kind",
            unique: true,
            filter: "\"State\" = 'Running'");

        migrationBuilder.CreateIndex(
            name: "IX_Jobs_VideoId_Kind",
            table: "Jobs",
            columns: new[] { "VideoId", "Kind" },
            unique: true);

        // Videos added before there were Jobs get the three an Import needs.
        migrationBuilder.Sql(
            """
            INSERT INTO "Jobs" ("VideoId", "Kind", "State", "Attempts", "EarliestStart", "Progress_Percent",
                "Progress_Message", "CreatedBy", "CreatedOn")
            SELECT "Videos"."Id", kinds.kind, 'Waiting', 0, now(), 0,
                'Waiting', "Videos"."CreatedBy", now()
            FROM "Videos"
            CROSS JOIN (VALUES (1, 'Details'), (2, 'Download'), (3, 'Transcription')) AS kinds (position, kind)
            WHERE "Videos"."State" = 'Submitted'
            ORDER BY "Videos"."Id", kinds.position;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Jobs");
    }
}
