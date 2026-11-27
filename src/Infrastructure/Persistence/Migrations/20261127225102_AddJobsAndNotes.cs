using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261127225102_AddJobsAndNotes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "FailureReason",
            table: "Videos",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "NoteIsFromThisImport",
            table: "Videos",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "NoteLocation",
            table: "Videos",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Jobs",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                VideoId = table.Column<int>(type: "integer", nullable: false),
                Command = table.Column<string>(type: "text", nullable: false),
                Data = table.Column<string>(type: "text", nullable: false),
                Lane = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                State = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                Attempts = table.Column<int>(type: "integer", nullable: false),
                NotBefore = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                LeaseToken = table.Column<Guid>(type: "uuid", nullable: true),
                LeaseUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                StartedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Duration = table.Column<TimeSpan>(type: "interval", nullable: true),
                LastError = table.Column<string>(type: "text", nullable: true),
                TraceParent = table.Column<string>(type: "text", nullable: true),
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

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Type = table.Column<string>(type: "text", nullable: false),
                Data = table.Column<string>(type: "text", nullable: false),
                TraceParent = table.Column<string>(type: "text", nullable: true),
                DeliveredOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                CreatedBy = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                UpdatedBy = table.Column<string>(type: "text", nullable: true),
                UpdatedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Jobs_Lane",
            table: "Jobs",
            column: "Lane",
            unique: true,
            filter: "\"State\" = 'Running'");

        migrationBuilder.CreateIndex(
            name: "IX_Jobs_VideoId_Command",
            table: "Jobs",
            columns: new[] { "VideoId", "Command" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_DeliveredOn",
            table: "OutboxMessages",
            column: "DeliveredOn");

        // Videos added before there were Jobs would otherwise stay Importing for good.
        migrationBuilder.Sql(
            """
            INSERT INTO "OutboxMessages" ("Type", "Data", "CreatedBy", "CreatedOn")
            SELECT 'VideoSubmittedEvent', json_build_object('VideoId', "Id")::text, 'migration', now()
            FROM "Videos"
            ORDER BY "Id"
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Jobs");

        migrationBuilder.DropTable(
            name: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "FailureReason",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "NoteIsFromThisImport",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "NoteLocation",
            table: "Videos");
    }
}
