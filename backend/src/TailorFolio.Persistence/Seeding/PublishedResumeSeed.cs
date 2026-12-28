using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Seeding;

internal static class PublishedResumeSeed
{
    // Freeze the initial public document. Later operator publications are independent.
    internal static string Bundle()
    {
        DocumentContent document = new(
            new("part-69", SemanticRole.Document)
            {
                Children = [
                    new("part-68", SemanticRole.Page) { Style = PageStyle(), Children = [
                        new("public-identity", SemanticRole.Header) { Presentation = BlockPresentation.RuledBlock, Style = HeaderStyle(), Children = [
                            new("part-1", SemanticRole.Heading) { Text = "Sai Vineeth Tallapudi", Level = 1, Presentation = BlockPresentation.DisplayHeading, Style = NameStyle() },
                            new("part-3", SemanticRole.Detail) { Text = "Full Stack Developer & FinTech Systems Architect", Style = HeadlineStyle() },
                            new("part-4", SemanticRole.Detail) { Text = "Hyderabad, India", Style = LocationStyle() },
                            new("part-11", SemanticRole.Group) { Presentation = BlockPresentation.WrappingRow, Style = ContactRowStyle(), Children = [
                                new("part-8", SemanticRole.Link) { Text = "Accounting Companion", Link = "link-1", Style = ContactLinkStyle() },
                                new("part-9", SemanticRole.Link) { Text = "GitHub", Link = "link-2", Style = ContactLinkStyle() },
                                new("part-10", SemanticRole.Link) { Text = "LinkedIn", Link = "link-3", Style = ContactLinkStyle() }
                            ] }
                        ] },
                        new("part-6", SemanticRole.Section) { Style = SectionStyle(), Children = [
                            new("part-2", SemanticRole.Heading) { Text = "Summary", Level = 2, Style = SectionHeadingStyle() },
                            new("part-5", SemanticRole.Text) { Text = "I founded Accounting Companion and created TallyConnector. I build .NET tools that let developers query accounting records, reconcile ledgers and sync Tally data with SQL databases. My approach draws on three years of audit and tax work." }
                        ] },
                        new("public-columns", SemanticRole.Columns) { Style = ColumnsStyle(), Children = [
                            new("public-main", SemanticRole.Column) { Weight = 2, Style = ColumnStyle(), Children = [
                                new("part-35", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-20", SemanticRole.Heading) { Text = "Experience", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-21-entry", SemanticRole.Article) { Presentation = BlockPresentation.Record, Style = ArticleStyle(), Children = [
                                        new("part-21", SemanticRole.Heading) { Text = "Founder & Principal Full-Stack Architect", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-21-metadata", SemanticRole.Group) { Presentation = BlockPresentation.DateRow, Style = DetailGroupStyle(), Children = [
                                            new("part-22", SemanticRole.Detail) { Text = "Accounting Companion", Style = MetadataStyle() },
                                            new("part-23", SemanticRole.Date) { Text = "Apr 2022 \u2013 Present", Style = MetadataStyle() }
                                        ] },
                                        new("part-25", SemanticRole.Text) { Text = "Built local accounting tools for developers and auditors. Designed a query system that retrieves only the requested Tally fields, reducing XML payloads by 95%." }
                                    ] },
                                    new("part-26-entry", SemanticRole.Article) { Presentation = BlockPresentation.Record, Style = ArticleStyle(), Children = [
                                        new("part-26", SemanticRole.Heading) { Text = "Independent Full-Stack Developer & FinTech Systems Consultant", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-26-metadata", SemanticRole.Group) { Presentation = BlockPresentation.DateRow, Style = DetailGroupStyle(), Children = [
                                            new("part-27", SemanticRole.Detail) { Text = "Upwork & direct clients", Style = MetadataStyle() },
                                            new("part-28", SemanticRole.Date) { Text = "Apr 2021 \u2013 Present", Style = MetadataStyle() }
                                        ] },
                                        new("part-30", SemanticRole.Text) { Text = "Delivered 33+ client projects, including Saudi e-invoicing software and two-way ERP integrations built with Django and React." }
                                    ] },
                                    new("part-31-entry", SemanticRole.Article) { Presentation = BlockPresentation.Record, Style = ArticleStyle(), Children = [
                                        new("part-31", SemanticRole.Heading) { Text = "CA Articled Assistant", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-31-metadata", SemanticRole.Group) { Presentation = BlockPresentation.DateRow, Style = DetailGroupStyle(), Children = [
                                            new("part-32", SemanticRole.Detail) { Text = "N Tatia & Associates", Style = MetadataStyle() },
                                            new("part-33", SemanticRole.Date) { Text = "Jul 2017 \u2013 Jul 2020", Style = MetadataStyle() }
                                        ] },
                                        new("part-34", SemanticRole.Text) { Text = "Conducted statutory, internal and tax audits. Automated audit schedules and GST reconciliation with Excel VBA, cutting preparation time by over 60%." }
                                    ] }
                                ] },
                                new("part-48", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-36", SemanticRole.Heading) { Text = "Projects", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-37-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-37", SemanticRole.Heading) { Text = "TallyConnector", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-38", SemanticRole.Link) { Text = "TallyConnector on GitHub", Link = "link-4", Style = BodyLinkStyle() },
                                        new("part-39", SemanticRole.Text) { Text = "Created an open-source .NET SDK that maps TallyPrime and Tally ERP 9 XML responses to typed C# models. Roslyn source generators produce TDL reports and XML serializers at build time." }
                                    ] },
                                    new("part-40-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-40", SemanticRole.Heading) { Text = "Tally Companion (TACOM)", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-41", SemanticRole.Link) { Text = "Tally Companion website", Link = "link-5", Style = BodyLinkStyle() },
                                        new("part-42", SemanticRole.Text) { Text = "Built a local REST API and an MCP server with 27 tools for querying financial records and auditing trial balances without sending books off the device." }
                                    ] },
                                    new("part-43-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-43", SemanticRole.Heading) { Text = "SyncTally", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-44", SemanticRole.Link) { Text = "SyncTally website", Link = "link-6", Style = BodyLinkStyle() },
                                        new("part-45", SemanticRole.Text) { Text = "Built an incremental sync engine that copies over 1,000 records per second from Tally to PostgreSQL, SQL Server, MySQL or SQLite." }
                                    ] },
                                    new("part-46-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-46", SemanticRole.Heading) { Text = "ERPNextDotNet and developer extensions", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-47", SemanticRole.Text) { Text = "Built a .NET client for the ERPNext REST API and VS Code extensions for TDL and Frappe developers." }
                                    ] }
                                ] }
                            ] },
                            new("public-supporting", SemanticRole.Sidebar) { Weight = 1, Style = ColumnStyle(), Children = [
                                new("part-19", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-12", SemanticRole.Heading) { Text = "Skills", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-13-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-13", SemanticRole.Heading) { Text = "Languages and backend", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-14", SemanticRole.Text) { Text = "C#, Python, TypeScript, SQL, TDL, .NET, ASP.NET Core, Entity Framework Core, Django" }
                                    ] },
                                    new("part-15-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-15", SemanticRole.Heading) { Text = "Web, desktop and mobile", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-16", SemanticRole.Text) { Text = "Angular, React, WinUI 3, WPF, Electron, .NET MAUI, Flutter" }
                                    ] },
                                    new("part-17-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-17", SemanticRole.Heading) { Text = "Data and accounting", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-18", SemanticRole.Text) { Text = "PostgreSQL, SQL Server, MySQL, SQLite, Power BI, TallyPrime, ERPNext, GST, ZATCA e-invoicing" }
                                    ] }
                                ] },
                                new("part-51", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-49", SemanticRole.Heading) { Text = "Achievements", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-50", SemanticRole.Text) { Text = "TallyConnector packages have been downloaded more than 24,000 times on NuGet." }
                                ] },
                                new("part-62", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-52", SemanticRole.Heading) { Text = "Certifications", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-53-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-53", SemanticRole.Heading) { Text = "Financial Business Accounting and MIS Reports", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-54", SemanticRole.Detail) { Text = "Issuer: Tally Education and Distribution Services Pvt. Ltd.", Style = MetadataStyle() },
                                        new("part-55", SemanticRole.Detail) { Text = "Issued: 2024-05", Style = MetadataStyle() }
                                    ] },
                                    new("part-56-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-56", SemanticRole.Heading) { Text = "Google IT Automation with Python Professional Certificate", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-57", SemanticRole.Detail) { Text = "Issuer: Google", Style = MetadataStyle() },
                                        new("part-58", SemanticRole.Detail) { Text = "Issued: 2020-09", Style = MetadataStyle() }
                                    ] },
                                    new("part-59-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-59", SemanticRole.Heading) { Text = "Getting Started with Google Gemini API", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-60", SemanticRole.Detail) { Text = "Issuer: Google DeepMind", Style = MetadataStyle() },
                                        new("part-61", SemanticRole.Detail) { Text = "Issued: 2026-05", Style = MetadataStyle() }
                                    ] }
                                ] },
                                new("part-67", SemanticRole.Section) { Style = SectionStyle(), Children = [
                                    new("part-63", SemanticRole.Heading) { Text = "Education", Level = 2, Style = SectionHeadingStyle() },
                                    new("part-64-entry", SemanticRole.Article) { Style = ArticleStyle(), Children = [
                                        new("part-64", SemanticRole.Heading) { Text = "CA IPCC & 3-Year Audit Articleship", Level = 3, Style = ArticleHeadingStyle() },
                                        new("part-65", SemanticRole.Detail) { Text = "Institution: The Institute of Chartered Accountants of India (ICAI)", Style = MetadataStyle() },
                                        new("part-66", SemanticRole.Detail) { Text = "2017 - 2020", Style = MetadataStyle() }
                                    ] }
                                ] }
                            ] }
                        ] }
                    ] }
                ]
            },
            PageMarginStyle(),
            [
                new("link-1", "https://accountingcompanion.com/"),
                new("link-2", "https://github.com/saivineeth100"),
                new("link-3", "https://www.linkedin.com/in/saivineeth/"),
                new("link-4", "https://github.com/Accounting-Companion/TallyConnector"),
                new("link-5", "https://tacom.accountingcompanion.com/"),
                new("link-6", "https://synctally.accountingcompanion.com/"),
            ]);
        return JsonSerializer.Serialize(new { formatVersion = 1, document }, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });
    }

    private static ImmutableDictionary<StyleToken, StyleValue> PageStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.Surface, new StyleColor("#FFFFFF"))
            .Add(StyleToken.BodyColor, new StyleColor("#172E28"))
            .Add(StyleToken.BodyFont, new StyleFont(new("sans", 1)))
            .Add(StyleToken.BodySize, new StyleLength(0.96m, StyleUnit.Em))
            .Add(StyleToken.LineHeight, new StyleNumber(1.52m))
            .Add(StyleToken.ItemGap, new StyleLength(1.55m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> HeaderStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ItemGap, new StyleLength(0.32m, StyleUnit.Em))
            .Add(StyleToken.RuleColor, new StyleColor("#ABC1B6"))
            .Add(StyleToken.RuleWidth, new StyleLength(0.065m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> NameStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.HeadingFont, new StyleFont(new("serif", 1)))
            .Add(StyleToken.HeadingColor, new StyleColor("#172E28"))
            .Add(StyleToken.HeadingSize, new StyleLength(2.85m, StyleUnit.Em))
            .Add(StyleToken.HeadingWeight, new StyleNumber(500m))
            .Add(StyleToken.LineHeight, new StyleNumber(1.2m));

    private static ImmutableDictionary<StyleToken, StyleValue> HeadlineStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.BodyColor, new StyleColor("#172E28"))
            .Add(StyleToken.BodySize, new StyleLength(1.125m, StyleUnit.Em))
            .Add(StyleToken.BodyWeight, new StyleNumber(600m));

    private static ImmutableDictionary<StyleToken, StyleValue> LocationStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.BodyColor, new StyleColor("#435951"));

    private static ImmutableDictionary<StyleToken, StyleValue> ContactRowStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ItemGap, new StyleLength(0.85m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> ContactLinkStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.LinkColor, new StyleColor("#12604E"))
            .Add(StyleToken.BodyWeight, new StyleNumber(600m));

    private static ImmutableDictionary<StyleToken, StyleValue> SectionStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.SectionGap, new StyleLength(0.72m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> SectionHeadingStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.HeadingColor, new StyleColor("#12604E"))
            .Add(StyleToken.HeadingFont, new StyleFont(new("serif", 1)))
            .Add(StyleToken.HeadingSize, new StyleLength(1.52m, StyleUnit.Em))
            .Add(StyleToken.HeadingWeight, new StyleNumber(600m))
            .Add(StyleToken.LineHeight, new StyleNumber(1.25m));

    private static ImmutableDictionary<StyleToken, StyleValue> ColumnsStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ColumnGap, new StyleLength(2.35m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> ColumnStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ItemGap, new StyleLength(1.65m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> ArticleStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ItemGap, new StyleLength(0.24m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> ArticleHeadingStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.HeadingColor, new StyleColor("#172E28"))
            .Add(StyleToken.HeadingFont, new StyleFont(new("sans", 1)))
            .Add(StyleToken.HeadingSize, new StyleLength(1m, StyleUnit.Em))
            .Add(StyleToken.HeadingWeight, new StyleNumber(650m))
            .Add(StyleToken.LineHeight, new StyleNumber(1.25m));

    private static ImmutableDictionary<StyleToken, StyleValue> DetailGroupStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.ItemGap, new StyleLength(0.58m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> MetadataStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.BodyColor, new StyleColor("#435951"))
            .Add(StyleToken.BodySize, new StyleLength(0.84m, StyleUnit.Em));

    private static ImmutableDictionary<StyleToken, StyleValue> BodyLinkStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.LinkColor, new StyleColor("#12604E"));

    private static ImmutableDictionary<StyleToken, StyleValue> PageMarginStyle() =>
        ImmutableDictionary<StyleToken, StyleValue>.Empty
            .Add(StyleToken.MarginTop, new StyleLength(1.4m, StyleUnit.Em))
            .Add(StyleToken.MarginRight, new StyleLength(1.4m, StyleUnit.Em))
            .Add(StyleToken.MarginBottom, new StyleLength(1.4m, StyleUnit.Em))
            .Add(StyleToken.MarginLeft, new StyleLength(1.4m, StyleUnit.Em));
}
