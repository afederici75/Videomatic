using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Videomatic.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261222214117_AddVideoDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Details_Channel",
            table: "Videos",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<TimeSpan>(
            name: "Details_Duration",
            table: "Videos",
            type: "interval",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Details_Title",
            table: "Videos",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "Details_Uploaded",
            table: "Videos",
            type: "date",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Details_Channel",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "Details_Duration",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "Details_Title",
            table: "Videos");

        migrationBuilder.DropColumn(
            name: "Details_Uploaded",
            table: "Videos");
    }
}
