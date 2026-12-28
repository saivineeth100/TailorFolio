using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261227222818_PublicResumePresentation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ReplaceSeed(migrationBuilder, "published-homepage-original.json", "published-homepage-presentation.json");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ReplaceSeed(migrationBuilder, "published-homepage-presentation.json", "published-homepage-original.json");
    }

    private static void ReplaceSeed(MigrationBuilder migrationBuilder, string currentSeed, string replacementSeed)
    {
        // Only refresh the stock publication. Operator publications and withdrawals survive any migration direction.
        migrationBuilder.Sql($"""
            UPDATE "PublishedResume"
            SET "Bundle" = {ReadSqlLiteral(replacementSeed)}::jsonb
            WHERE "Id" = 1 AND "Bundle" = {ReadSqlLiteral(currentSeed)}::jsonb;
            """);
    }

    private static string ReadSqlLiteral(string resource)
    {
        var assembly = typeof(_20261227222818_PublicResumePresentation).Assembly;
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing homepage seed resource '{resource}'.");
        using var reader = new StreamReader(stream);
        // Use an explicit escape string so the JSON has the same meaning under any server setting.
        var escaped = reader.ReadToEnd().Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("'", "''", StringComparison.Ordinal);
        return $"E'{escaped}'";
    }
}
