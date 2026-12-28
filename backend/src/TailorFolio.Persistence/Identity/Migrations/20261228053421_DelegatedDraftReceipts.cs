using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228053421_DelegatedDraftReceipts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "GrantId",
            table: "Receipts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "GrantVersion",
            table: "Receipts",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ResultId",
            table: "Receipts",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "receipt_grant_pair",
            table: "Receipts",
            sql: "(\"GrantId\" IS NULL) = (\"GrantVersion\" IS NULL)\nAND (\"GrantId\" IS NULL OR (\"GrantVersion\" > 0 AND \"ResultId\" IS NOT NULL))");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "receipt_grant_pair",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "GrantId",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "GrantVersion",
            table: "Receipts");

        migrationBuilder.DropColumn(
            name: "ResultId",
            table: "Receipts");
    }
}
