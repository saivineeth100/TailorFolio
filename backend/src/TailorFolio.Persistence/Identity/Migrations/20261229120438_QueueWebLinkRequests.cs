using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261229120438_QueueWebLinkRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "Pending",
            table: "WebLinkRequests",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "IX_WebLinkRequests_ObservedAt",
            table: "WebLinkRequests",
            column: "ObservedAt",
            filter: " \"Pending\" ");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_WebLinkRequests_ObservedAt",
            table: "WebLinkRequests");

        migrationBuilder.DropColumn(
            name: "Pending",
            table: "WebLinkRequests");
    }
}
