using System.Runtime.CompilerServices;

namespace TailorFolio.Domain.Resumes;

internal static class Identity
{
    public static string Required(string value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, name);
        return value;
    }
}

public sealed record DraftId(string Workspace, string Value)
{
    public string Workspace { get; } = Identity.Required(Workspace);
    public string Value { get; } = Identity.Required(Value);
}

public sealed record DraftItemId(DraftId Draft, string Value)
{
    public DraftId Draft { get; } = Draft ?? throw new ArgumentNullException(nameof(Draft));
    public string Value { get; } = Identity.Required(Value);
}

public sealed record MasterRecordId(string Workspace, string Value)
{
    public string Workspace { get; } = Identity.Required(Workspace);
    public string Value { get; } = Identity.Required(Value);
}

public sealed record FieldKey(string Value)
{
    public string Value { get; } = Identity.Required(Value);
}

public sealed record DraftFieldId(DraftItemId Item, FieldKey Key)
{
    public DraftItemId Item { get; } = Item ?? throw new ArgumentNullException(nameof(Item));
    public FieldKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));
}

public sealed record MasterFieldId(MasterRecordId Record, FieldKey Key)
{
    public MasterRecordId Record { get; } = Record ?? throw new ArgumentNullException(nameof(Record));
    public FieldKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));
}

public sealed record SourceVersion
{
    public MasterFieldId Field { get; }
    public int Version { get; }

    public SourceVersion(MasterFieldId field, int version)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        Field = field;
        Version = version;
    }
}
