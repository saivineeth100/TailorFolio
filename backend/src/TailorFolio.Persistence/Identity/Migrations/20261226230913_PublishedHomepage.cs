using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261226230913_PublishedHomepage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "PublishedResume",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublishedResume", x => x.Id);
                table.CheckConstraint("published_resume_site_root", "\"Id\" = 1");
            });

        // Carry forward the public content served at / before publications were stored.
        migrationBuilder.InsertData(
            table: "PublishedResume",
            columns: ["Id", "Bundle"],
            columnTypes: ["integer", "jsonb"],
            values: [1, """
                {
                  "formatVersion": 1,
                  "document": {
                    "page": {
                      "MarginTop": {"$type": "length", "value": 1.4, "unit": 2},
                      "MarginRight": {"$type": "length", "value": 1.4, "unit": 2},
                      "MarginBottom": {"$type": "length", "value": 1.4, "unit": 2},
                      "MarginLeft": {"$type": "length", "value": 1.4, "unit": 2}
                    },
                    "destinations": [
                      {"handle": "link-1", "destination": "https://accountingcompanion.com/"},
                      {"handle": "link-2", "destination": "https://github.com/saivineeth100"},
                      {"handle": "link-3", "destination": "https://www.linkedin.com/in/saivineeth/"},
                      {"handle": "link-4", "destination": "https://github.com/Accounting-Companion/TallyConnector"},
                      {"handle": "link-5", "destination": "https://tacom.accountingcompanion.com/"},
                      {"handle": "link-6", "destination": "https://synctally.accountingcompanion.com/"}
                    ],
                    "root":
                      {"handle": "part-69", "role": "Document", "style": {}, "children": [
                        {"handle": "part-68", "role": "Page", "style": {
                          "Surface": {"$type": "color", "hex": "#FFFFFF"},
                          "ItemGap": {"$type": "length", "value": 1.35, "unit": 2}
                        }, "children": [
                          {"handle": "part-1", "role": "Heading", "text": "Sai Vineeth Tallapudi", "level": 1, "style": {
                            "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                            "HeadingColor": {"$type": "color", "hex": "#203961"},
                            "HeadingSize": {"$type": "length", "value": 2.25, "unit": 2},
                            "HeadingWeight": {"$type": "number", "value": 500},
                            "LineHeight": {"$type": "number", "value": 1.2}
                          }, "children": []},
                          {"handle": "part-6", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-2", "role": "Heading", "text": "Summary", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-3", "role": "Detail", "text": "Headline: Full Stack Developer & FinTech Systems Architect", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-4", "role": "Detail", "text": "Location: Hyderabad, India", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-5", "role": "Text", "text": "I founded Accounting Companion and created TallyConnector. I build .NET tools that let developers query accounting records, reconcile ledgers and sync Tally data with SQL databases. My approach draws on three years of audit and tax work.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-11", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-7", "role": "Heading", "text": "Contacts", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-8", "role": "Link", "text": "https://accountingcompanion.com/", "link": "link-1", "style": {}, "children": []},
                            {"handle": "part-9", "role": "Link", "text": "https://github.com/saivineeth100", "link": "link-2", "style": {}, "children": []},
                            {"handle": "part-10", "role": "Link", "text": "https://www.linkedin.com/in/saivineeth/", "link": "link-3", "style": {}, "children": []}
                          ]},
                          {"handle": "part-19", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-12", "role": "Heading", "text": "Skills", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-13", "role": "Heading", "text": "Languages and backend", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-14", "role": "Text", "text": "C#, Python, TypeScript, SQL, TDL, .NET, ASP.NET Core, Entity Framework Core, Django", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-15", "role": "Heading", "text": "Web, desktop and mobile", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-16", "role": "Text", "text": "Angular, React, WinUI 3, WPF, Electron, .NET MAUI, Flutter", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-17", "role": "Heading", "text": "Data and accounting", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-18", "role": "Text", "text": "PostgreSQL, SQL Server, MySQL, SQLite, Power BI, TallyPrime, ERPNext, GST, ZATCA e-invoicing", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-35", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-20", "role": "Heading", "text": "Employment", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-21", "role": "Heading", "text": "Founder & Principal Full-Stack Architect", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-22", "role": "Detail", "text": "Employer: Accounting Companion", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-23", "role": "Detail", "text": "2022-04", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-24", "role": "Detail", "text": "Ongoing", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-25", "role": "Text", "text": "Built local accounting tools for developers and auditors. Designed a query system that retrieves only the requested Tally fields, reducing XML payloads by 95%.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-26", "role": "Heading", "text": "Independent Full-Stack Developer & FinTech Systems Consultant", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-27", "role": "Detail", "text": "Employer: Upwork & direct clients", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-28", "role": "Detail", "text": "2021-04", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-29", "role": "Detail", "text": "Ongoing", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-30", "role": "Text", "text": "Delivered 33+ client projects, including Saudi e-invoicing software and two-way ERP integrations built with Django and React.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-31", "role": "Heading", "text": "CA Articled Assistant", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-32", "role": "Detail", "text": "Employer: N Tatia & Associates", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-33", "role": "Detail", "text": "2017-07 - 2020-07", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-34", "role": "Text", "text": "Conducted statutory, internal and tax audits. Automated audit schedules and GST reconciliation with Excel VBA, cutting preparation time by over 60%.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-48", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-36", "role": "Heading", "text": "Projects", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-37", "role": "Heading", "text": "TallyConnector", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-38", "role": "Link", "text": "https://github.com/Accounting-Companion/TallyConnector", "link": "link-4", "style": {}, "children": []},
                            {"handle": "part-39", "role": "Text", "text": "Created an open-source .NET SDK that maps TallyPrime and Tally ERP 9 XML responses to typed C# models. Roslyn source generators produce TDL reports and XML serializers at build time.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-40", "role": "Heading", "text": "Tally Companion (TACOM)", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-41", "role": "Link", "text": "https://tacom.accountingcompanion.com/", "link": "link-5", "style": {}, "children": []},
                            {"handle": "part-42", "role": "Text", "text": "Built a local REST API and an MCP server with 27 tools for querying financial records and auditing trial balances without sending books off the device.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-43", "role": "Heading", "text": "SyncTally", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-44", "role": "Link", "text": "https://synctally.accountingcompanion.com/", "link": "link-6", "style": {}, "children": []},
                            {"handle": "part-45", "role": "Text", "text": "Built an incremental sync engine that copies over 1,000 records per second from Tally to PostgreSQL, SQL Server, MySQL or SQLite.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-46", "role": "Heading", "text": "ERPNextDotNet and developer extensions", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-47", "role": "Text", "text": "Built a .NET client for the ERPNext REST API and VS Code extensions for TDL and Frappe developers.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-51", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-49", "role": "Heading", "text": "Achievements", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-50", "role": "Text", "text": "TallyConnector packages have been downloaded more than 24,000 times on NuGet.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-62", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-52", "role": "Heading", "text": "Certifications", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-53", "role": "Heading", "text": "Financial Business Accounting and MIS Reports", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-54", "role": "Detail", "text": "Issuer: Tally Education and Distribution Services Pvt. Ltd.", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-55", "role": "Detail", "text": "Issued: 2024-05", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-56", "role": "Heading", "text": "Google IT Automation with Python Professional Certificate", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-57", "role": "Detail", "text": "Issuer: Google", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-58", "role": "Detail", "text": "Issued: 2020-09", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-59", "role": "Heading", "text": "Getting Started with Google Gemini API", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-60", "role": "Detail", "text": "Issuer: Google DeepMind", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-61", "role": "Detail", "text": "Issued: 2026-05", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]},
                          {"handle": "part-67", "role": "Section", "style": {
                            "SectionGap": {"$type": "length", "value": 0.35, "unit": 2}
                          }, "children": [
                            {"handle": "part-63", "role": "Heading", "text": "Education", "level": 2, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.45, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-64", "role": "Heading", "text": "CA IPCC & 3-Year Audit Articleship", "level": 3, "style": {
                              "HeadingFont": {"$type": "font", "face": {"id": "serif", "version": 1}},
                              "HeadingColor": {"$type": "color", "hex": "#203961"},
                              "HeadingSize": {"$type": "length", "value": 1.12, "unit": 2},
                              "HeadingWeight": {"$type": "number", "value": 650},
                              "LineHeight": {"$type": "number", "value": 1.2}
                            }, "children": []},
                            {"handle": "part-65", "role": "Detail", "text": "Institution: The Institute of Chartered Accountants of India (ICAI)", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []},
                            {"handle": "part-66", "role": "Detail", "text": "2017 - 2020", "style": {
                              "BodyColor": {"$type": "color", "hex": "#243143"}
                            }, "children": []}
                          ]}
                        ]}
                      ]}
                  }
                }
                """]);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PublishedResume");
    }
}
