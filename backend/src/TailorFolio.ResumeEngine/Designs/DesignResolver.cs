namespace TailorFolio.ResumeEngine.Designs;

public static class DesignResolver
{
    /// <summary>
    /// Checks the complete active and unplaced design against authorized inputs. A rejection contains a repair
    /// diagnostic and no partial render plan. The tree and pinned theme definitions remain reusable snapshots.
    /// </summary>
    public static DesignResult Resolve(DesignTree tree, DesignInputs inputs, DesignLimits? limits = null)
    {
        var (validated, issue) = new DesignValidator(tree, inputs, limits ?? new()).Validate();
        return validated is not null ? new ThemeResolver(tree, validated, inputs).Resolve() : new(null, issue);
    }
}
