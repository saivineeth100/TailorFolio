using System.Text.Json.Serialization;

namespace TailorFolio.Application.Drafts;

/// <summary>Record preferences apply after workspace, application and field eligibility.</summary>
public sealed record DraftPreferences(Guid[] Pinned, Guid[] Preferred, Guid[] Excluded);

/// <summary>Use the draft-local item and matching field key. The server resolves its source.</summary>
public sealed record DraftCommand(string Action, Guid Item, string Key,
    string? Text = null, Guid? Option = null, int? SourceVersion = null);

public sealed record EditDraft(Guid RequestId, int ExpectedVersion, DraftCommand[] Commands, DraftPreferences? Preferences = null)
{
    /// <summary>When supplied, lists every draft-local item exactly once in the new content order.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid[]? ItemOrder { get; init; }
}
public sealed record SourceReview(int Version, string Text);
public sealed record WordingOption(Guid Id, string Name, string Text, int SourceVersion, bool Stale);
