using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261231104047_WorkspaceDeletion : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "DeletedAt",
            table: "Workspaces",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.UpdateData(
            table: "Workspaces",
            keyColumn: "Id",
            keyValue: new Guid("11a4f616-a05c-48e5-86b8-33ed129ef220"),
            column: "DeletedAt",
            value: null);

        migrationBuilder.UpdateData(
            table: "Workspaces",
            keyColumn: "Id",
            keyValue: new Guid("86b7e456-4932-47ef-ac2e-02f4bf654941"),
            column: "DeletedAt",
            value: null);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DeletedAt",
            table: "Workspaces");
    }
}
