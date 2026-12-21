using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Resumes;

/// <summary>Original text deliberately authored in a draft, with no master source.</summary>
public sealed record ResumeOnlyField
{
    public DraftFieldId Target { get; }
    public string Text { get; }

    public ResumeOnlyField(DraftFieldId target, string text)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Target = target;
        Text = text;
    }

    public override string ToString() => nameof(ResumeOnlyField);
}
