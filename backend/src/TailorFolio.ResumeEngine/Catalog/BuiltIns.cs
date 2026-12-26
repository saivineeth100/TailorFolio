using System.Collections.Frozen;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;

namespace TailorFolio.ResumeEngine.Catalog;

public enum ComponentSlotKind { Text, StartDate, EndDate, Link, Lines }

public sealed record ComponentSlot(string Name, ComponentSlotKind Kind, bool Required = true);

public static class BuiltIns
{
    public static ComponentKey Heading { get; } = new("heading", 1);

    private static readonly FrozenDictionary<ComponentKey, IReadOnlyList<ComponentSlot>> Registrations =
        new Dictionary<ComponentKey, IReadOnlyList<ComponentSlot>>
        {
            [Heading] = Slots(new ComponentSlot("text", ComponentSlotKind.Text)),
            [new("text", 1)] = Slots(new ComponentSlot("text", ComponentSlotKind.Text)),
            [new("spacer", 1)] = Slots(),
            [new("date-range", 1)] = Slots(new("start", ComponentSlotKind.StartDate, Required: false),
                new("end", ComponentSlotKind.EndDate, Required: false)),
            [new("contact-item", 1)] = Slots(new("value", ComponentSlotKind.Text),
                new("label", ComponentSlotKind.Text, Required: false)),
            [new("link", 1)] = Slots(new("destination", ComponentSlotKind.Link),
                new("label", ComponentSlotKind.Text, Required: false)),
            [new("bullet-list", 1)] = Slots(new ComponentSlot("items", ComponentSlotKind.Lines))
        }.ToFrozenDictionary();

    public static bool CanRender(ComponentKey key) => Registrations.ContainsKey(key) ||
        RecordComponents.FindKind(key) is not null;

    /// <summary>Record components require typed selections. A primitive recipe can only use these slots.</summary>
    public static IReadOnlyList<ComponentSlot>? FindSlots(ComponentKey key) => Registrations.GetValueOrDefault(key);

    public static IReadOnlyCollection<ComponentKey> PrimitiveKeys => Registrations.Keys;

    public static IEnumerable<string> BindableFields(RecordKind kind, ComponentSlotKind slot) =>
        ProfileRules.StandardFields(kind).Where(field => AcceptsField(kind, slot, field));

    internal static bool AcceptsField(RecordKind? record, ComponentSlotKind slot, string field)
    {
        if (record is null) return slot == ComponentSlotKind.Text && field == "text";
        if (field == "context" || !ProfileRules.IsStandardField(record.Value, field)) return false;
        return slot switch
        {
            ComponentSlotKind.Text => field is not ("ongoing" or "nonExpiring" or "links"),
            ComponentSlotKind.StartDate => field is "start" or "issued",
            ComponentSlotKind.EndDate => field is "end" or "expiry",
            ComponentSlotKind.Link => field is "website" or "social" or "verificationUrl" or "links",
            ComponentSlotKind.Lines => field is "responsibilities" or "duties" or "modules" or "topics" or "coursework",
            _ => false
        };
    }

    private static IReadOnlyList<ComponentSlot> Slots(params ComponentSlot[] slots) => Array.AsReadOnly(slots);
}
