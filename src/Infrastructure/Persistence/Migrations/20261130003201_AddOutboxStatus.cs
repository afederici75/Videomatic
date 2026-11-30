using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Videomatic.SharedKernel.Events;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261130003201_AddOutboxStatus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AttemptCount",
            table: "OutboxMessages",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "Error",
            table: "OutboxMessages",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ProcessedTimestamp",
            table: "OutboxMessages",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Status",
            table: "OutboxMessages",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            // Written by hand: events saved by an earlier build are waiting to be published.
            defaultValue: nameof(OutboxMessageStatus.Pending));
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AttemptCount",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Error",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "ProcessedTimestamp",
            table: "OutboxMessages");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "OutboxMessages");
    }
}
