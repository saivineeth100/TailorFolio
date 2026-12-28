using System.Collections.Immutable;
using TailorFolio.Application.Drafts;
using TailorFolio.Domain.Catalog;
using TailorFolio.Domain.Profiles;
using TailorFolio.Domain.Resumes;
using TailorFolio.ResumeEngine.Designs;
using TailorFolio.ResumeEngine.Documents;

namespace TailorFolio.Persistence.Drafts;

public sealed partial class DraftStore
{
    // All starter thumbnails use the same isolated sample. No workspace records enter this projection.
    private static StudioTemplate[] BuildStarterTemplates()
    {
        var sample = LayoutSampleSeed.Create();

        var draft = new DraftId("sample", "sample");
        var records = sample.Select(record => (Id: Guid.NewGuid(), Record: record)).ToArray();
        var inputs = new DesignInputs
        {
            Items = records.ToImmutableDictionary(
                entry => new DraftItemId(draft, entry.Id.ToString()),
                entry => new DesignSelection(entry.Record.Kind, [.. entry.Record.Fields.Keys.Select(key => new FieldKey(key))]))
        };
        var tree = InitialDesign(draft, records.Select(entry => entry.Id).ToArray(), inputs).ToTree(draft)
            ?? throw new InvalidOperationException("Invalid layout sample design.");
        ImmutableArray<DocumentField> fields = [.. records.SelectMany(entry => entry.Record.Fields.Select(field =>
        {
            var id = entry.Id.ToString();
            var target = new DraftFieldId(new(draft, id), new(field.Key));
            return new DocumentField(target, field.Value) { Binding = new(target, new(draft.Workspace, id), 1) };
        }))];

        return [.. TemplatePresets.All.Select(preset =>
        {
            var plan = TemplateCompiler.Compile(preset.Recipe, tree, inputs).Plan
                ?? throw new InvalidOperationException("Cannot compile layout sample for " + preset.Id);
            var document = DocumentResolver.ResolveRecipient(new(plan.Tree, inputs, fields), [])
                ?? throw new InvalidOperationException("Cannot render layout sample for " + preset.Id);
            return new StudioTemplate(preset.Id, preset.Version, preset.Name)
            {
                HasSuggestedTheme = preset.Recipe.SuggestedTheme is not null,
                Sample = document
            };
        })];
    }
}
