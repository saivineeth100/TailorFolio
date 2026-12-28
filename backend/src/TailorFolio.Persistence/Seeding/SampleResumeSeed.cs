namespace TailorFolio.Persistence.Seeding;

internal static class SampleResumeSeed
{
    internal static (string Title, string Summary)[] Create() =>
    [
        (".NET SDK Developer",
            "I build .NET SDKs and developer tools for accounting systems. I created TallyConnector to give C# developers typed access to Tally data."),
        ("FinTech Systems Architect",
            "I combine three years of audit experience with software engineering to build local accounting tools, ledger integrations and SQL replication systems.")
    ];
}
