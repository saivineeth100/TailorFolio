using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.ResumeEngine.Catalog;

namespace TailorFolio.ResumeEngine.Designs;

[Flags]
internal enum DesignRole
{
    Document = 1, Theme = 2, Page = 4, Stack = 8, Columns = 16, Column = 32, Sidebar = 64,
    Header = 128, Footer = 256, Section = 512, Record = 1024, Primitive = 2048, Link = 4096, Summary = 8192
}

internal readonly record struct SlotRule(DesignSlot Slot, DesignRole Roles, int Min = 0, int Max = int.MaxValue);

internal static class DesignGrammar
{
    internal const int MaxColumnWeight = 12;
    internal static ComponentKey InlineProjectLink { get; } = new("link", 2);

    private const DesignRole Inline = DesignRole.Primitive | DesignRole.Record | DesignRole.Summary;
    private const DesignRole Flow = Inline | DesignRole.Section | DesignRole.Stack | DesignRole.Columns;

    internal static DesignRole? Role(ComponentKey key, DesignInputs inputs)
    {
        var role = key.Id switch
        {
            "document" => DesignRole.Document,
            "theme-provider" => DesignRole.Theme,
            "page-layout" => DesignRole.Page,
            "stack" => DesignRole.Stack,
            "columns" => DesignRole.Columns,
            "column" => DesignRole.Column,
            "sidebar" => DesignRole.Sidebar,
            "running-header" => DesignRole.Header,
            "running-footer" => DesignRole.Footer,
            "section" => DesignRole.Section,
            "summary-block" => DesignRole.Summary,
            "link" => DesignRole.Link,
            _ => (DesignRole?)null
        };
        if (role is not null) return key.Version == 1 || key == InlineProjectLink ? role : null;
        if (RecordComponents.FindKind(key) is not null) return DesignRole.Record;
        if (BuiltIns.FindSlots(key) is not null) return DesignRole.Primitive;
        if (BuiltIns.CanRender(new ComponentKey(key.Id, 1))) return null;
        return inputs.CustomComponents.ContainsKey(key) ? DesignRole.Record : null;
    }

    internal static bool AllowsVariant(ComponentKey component, string? variant) =>
        variant is null || RecordComponents.Variants(component).Any(choice => choice.Id == variant);

    internal static SlotRule[] Slots(DesignRole role, RecordKind? kind, bool custom) => role switch
    {
        DesignRole.Document => [new(DesignSlot.Page, DesignRole.Page, 1, 1)],
        DesignRole.Page => [
            new(DesignSlot.Header, DesignRole.Header, Max: 1),
            new(DesignSlot.Body, Flow, 1, 1),
            new(DesignSlot.Footer, DesignRole.Footer, Max: 1)],
        DesignRole.Columns => [new(DesignSlot.Columns, DesignRole.Column | DesignRole.Sidebar, 1)],
        DesignRole.Stack or DesignRole.Column or DesignRole.Sidebar => [new(DesignSlot.Content, Flow)],
        DesignRole.Header or DesignRole.Footer or DesignRole.Section => [new(DesignSlot.Content, Inline)],
        DesignRole.Record when custom => [],
        DesignRole.Record when kind == RecordKind.About => [
            new(DesignSlot.Content, DesignRole.Primitive), new(DesignSlot.Summary, DesignRole.Summary, Max: 1)],
        DesignRole.Record => [
            new(DesignSlot.Content, DesignRole.Primitive),
            new(DesignSlot.Records, DesignRole.Record),
            new(DesignSlot.Links, DesignRole.Link)],
        _ => []
    };
}
