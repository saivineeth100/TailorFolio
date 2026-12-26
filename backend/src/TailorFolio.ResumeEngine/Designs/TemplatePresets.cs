using TailorFolio.Domain.Profiles;

namespace TailorFolio.ResumeEngine.Designs;

/// <summary>Starter layouts in reading order, using exact versions from the trusted catalog.</summary>
public static class TemplatePresets
{
    private static readonly TemplateSection Employment = new(RecordKind.Employment, new("employment-record", 1));
    private static readonly TemplateSection Education = new(RecordKind.Education, new("education-record", 1));
    private static readonly TemplateSection Projects = new(RecordKind.Project, new("project-record", 1));
    private static readonly TemplateSection Credentials = new(RecordKind.Certification, new("certification-record", 1));
    private static readonly TemplateSection Skills = new(RecordKind.Skill, new("skill-record", 1));

    public static TemplateRecipe SingleColumn { get; } =
        new(TemplateLayout.SingleColumn, [new([Employment, Projects, Education, Credentials, Skills])]);

    public static TemplateRecipe SequentialColumns { get; } =
        new(TemplateLayout.SequentialColumns, [new([Employment, Projects]), new([Education, Credentials, Skills])]);

    public static TemplateRecipe Sidebar { get; } = new(TemplateLayout.Sidebar,
        [new([Employment, Projects with { Variant = "compact" }]) { Weight = 2 }, new([Credentials, Skills])]);
}
