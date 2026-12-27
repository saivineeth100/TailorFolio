using System.Collections.Immutable;
using TailorFolio.Application.Catalog;
using TailorFolio.Application.Operations;
using TailorFolio.Domain.Profiles;
using TailorFolio.ResumeEngine.Catalog;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Application.Drafts;

public sealed record StudioVersion(string Id, int Version);
public sealed record StudioTemplate(string Id, int Version, string Name)
{
    public bool Saved { get; init; }
    public bool HasSuggestedTheme { get; init; }
    public DocumentContent? Sample { get; init; }
}
public sealed record StudioTheme(string Id, int Version, string Name, ImmutableDictionary<StyleToken, StyleValue> Tokens);
public sealed record StudioBinding(string Field, bool Editable);
public sealed record StudioSlot(string Name, bool Required, StudioBinding[] Choices);
public sealed record StudioPrimitive(string Id, int Version, StudioSlot[] Slots);
public sealed record StudioVariant(string Id, string Label)
{
    public bool HasRule { get; init; }
}
public sealed record StudioRecord(RecordKind Kind, string Component, StudioPrimitive[] Primitives)
{
    public int ComponentVersion { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? StyleScopeLabel { get; init; }
    public ImmutableArray<StudioVariant> Variants { get; init; } = [];
}
public sealed record StudioLibrary(StudioTemplate[] Templates, StudioTheme[] Themes, CustomComponentVersion[] Components,
    StudioRecord[] Records, FontFaceKey[] Fonts);
public sealed record StudioItem(Guid Id, RecordKind? Kind, string[] Fields);
public sealed record StudioDraft(DraftDesignVersion Reference, DraftDesignDocument Design, StudioItem[] Items);
public sealed record StudioCandidate(int ExpectedVersion, DraftDesignDocument Design);
public sealed record ApplyStudioTemplate(int ExpectedVersion, DraftDesignDocument Design, StudioVersion Template, bool ApplyTheme);
public sealed record SaveStudioTemplate(Guid RequestId, int ExpectedVersion, string Name, int ExpectedDraftVersion, DraftDesignDocument Design);
public sealed record SaveStudioTheme(Guid RequestId, int ExpectedVersion, string Name, ImmutableDictionary<StyleToken, StyleValue> Tokens);
public sealed record StudioPlacementReview(string Node, string Reason);
public sealed record StudioLayout(DraftDesignDocument Design, StudioPlacementReview[] Review);
public sealed record StudioResult<T>(T? Value, string? Error) where T : class;

public interface IDesignStudio
{
    Task<StudioLibrary?> LibraryAsync(Owner owner, CancellationToken token);
    Task<StudioResult<StudioDraft>> OpenAsync(Owner owner, Guid draft, CancellationToken token);
    Task<StudioResult<DocumentPreview>> PreviewCandidateAsync(Owner owner, Guid draft, StudioCandidate request, CancellationToken token);
    Task<StudioResult<StudioLayout>> ApplyTemplateAsync(Owner owner, Guid draft, ApplyStudioTemplate request, CancellationToken token);
    Task<StudioResult<StudioTemplate>> SaveTemplateAsync(Owner owner, Guid draft, Guid id, SaveStudioTemplate request, CancellationToken token);
    Task<StudioResult<StudioTheme>> SaveThemeAsync(Owner owner, Guid id, SaveStudioTheme request, CancellationToken token);
}
