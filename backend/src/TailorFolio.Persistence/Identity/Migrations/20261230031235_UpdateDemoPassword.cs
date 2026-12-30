using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261230031235_UpdateDemoPassword : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "e7c502a9-33d0-4c7d-b738-bfae18fd9981",
            columns: new[] { "ConcurrencyStamp", "PasswordHash", "SecurityStamp" },
            values: new object[] { "d6e25877-9d30-4cfc-9272-722ff3c91ed7", "AQAAAAIAAYagAAAAEDj3585YNc1Re/Xmo9lIBM8i85lujMy+heAQ3xwMgtQrjlo9FDo4i99k6n4/vYacPw==", "850da588-cbb5-48d5-a603-ba5ae84e2860" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.UpdateData(
            table: "AspNetUsers",
            keyColumn: "Id",
            keyValue: "e7c502a9-33d0-4c7d-b738-bfae18fd9981",
            columns: new[] { "ConcurrencyStamp", "PasswordHash", "SecurityStamp" },
            values: new object[] { "a372dd27-2e48-40cc-8caf-1db262365e14", "AQAAAAIAAYagAAAAELYsRr8rmNCXqjI9je/TfR+yYRGmzhqgiO7ycdSonmt+xK9xCwdvJAkfnTYpsPqkDA==", "752f2619-463b-423a-a10d-589628129832" });
    }
}
