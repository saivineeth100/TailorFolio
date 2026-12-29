using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228175522_WebPageVisibility : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "VisibleAt",
            table: "WebPageRequests",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "web_page_visibility_window",
            table: "WebPageRequests",
            sql: "\"VisibleAt\" IS NULL OR\n    (\"VisibleAt\" >= \"ObservedAt\" + interval '1 second' AND \"VisibleAt\" < \"DetailUntil\")");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "web_page_visibility_window",
            table: "WebPageRequests");

        migrationBuilder.DropColumn(
            name: "VisibleAt",
            table: "WebPageRequests");
    }
}
