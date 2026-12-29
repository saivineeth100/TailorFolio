using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228184308_WebPagePixel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "PixelAt",
            table: "WebPageRequests",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "web_page_pixel_window",
            table: "WebPageRequests",
            sql: " \"PixelAt\" IS NULL OR (\"PixelAt\" >= \"ObservedAt\" AND \"PixelAt\" < \"DetailUntil\") ");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "web_page_pixel_window",
            table: "WebPageRequests");

        migrationBuilder.DropColumn(
            name: "PixelAt",
            table: "WebPageRequests");
    }
}
