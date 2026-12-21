using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Resumes;

/// <summary>A missing replacement inherits the accepted master value. Hiding preserves the wording.</summary>
public sealed record BoundField
{
    public FieldBinding Binding { get; private init; }
    public string? Replacement { get; private init; }
    public bool Hidden { get; init; }
    public bool Locked { get; init; }

    public BoundField(FieldBinding binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        Binding = binding;
    }

    /// <summary>
    /// Checks a proposed rewrite against the existing binding. Rejected proposals return
    /// the original field. Authorization and factual review remain the caller's responsibility.
    /// </summary>
    public bool TryReplace(IReadOnlyList<SourceVersion> sources, string wording, out BoundField result)
    {
        if (Locked || sources is not [var source] || source != Binding.Source || string.IsNullOrWhiteSpace(wording))
        {
            result = this;
            return false;
        }

        result = this with { Replacement = wording };
        return true;
    }

    public BoundField CopyTo(DraftItemId newItem) => this with { Binding = Binding.CopyTo(newItem) };

    public override string ToString() => nameof(BoundField);
}
