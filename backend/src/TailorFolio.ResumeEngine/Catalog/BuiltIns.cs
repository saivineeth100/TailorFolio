using System.Collections.Frozen;
using TailorFolio.Domain.Catalog;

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

    private static IReadOnlyList<ComponentSlot> Slots(params ComponentSlot[] slots) => Array.AsReadOnly(slots);
}
