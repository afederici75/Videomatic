using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261212003436_AddOutboxQueue : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ClaimedUntil",
            table: "OutboxMessages",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DueOn",
            table: "OutboxMessages",
            type: "timestamp with time zone",
            nullable: false,
            defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_Status_DueOn",
            table: "OutboxMessages",
            columns: new[] { "Status", "DueOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_OutboxMessages_Status_DueOn",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ClaimedUntil",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "DueOn",
            table: "OutboxMessages");
    }
}
