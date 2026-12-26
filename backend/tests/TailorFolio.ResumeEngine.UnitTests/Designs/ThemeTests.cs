using TailorFolio.Domain.Catalog;
using TailorFolio.ResumeEngine.Designs;
using static TailorFolio.ResumeEngine.Designs.StyleToken;
using static TailorFolio.ResumeEngine.UnitTests.Designs.DesignFixture;

namespace TailorFolio.ResumeEngine.UnitTests.Designs;

public sealed class ThemeTests
{
    private static readonly StyleColor Navy = new("#244A82");
    private static readonly StyleColor Purple = new("#613B85");
    private static readonly StyleColor Green = new("#165A54");
    private static readonly ThemeKey BaseTheme = new("editorial", 1);
    private static readonly ThemeKey Company = new("company", 2);
    private static readonly FontFaceKey Font = new("noto-sans", 1);

    [Fact]
    public void LocalHeadingWinsUntilResetAndItsSiblingsKeepTheirOwnColor()
    {
        var tree = Tree(("experience", Record("employment-record", Employment, "role")),
            ("project", Record("project-record", Project, "project", "demo")),
            ("demo", Node("link") with { LinkKey = "demo" }))
            .Change("body", _ => Node("stack", "experience", "project"))
            .Change("project", node => node with { Overrides = Tokens((HeadingColor, Green), (HeadingWeight, new StyleNumber(700))) });
        tree = tree with { Theme = Company };
        var inputs = Inputs with
        {
            Fonts = [Font],
            Themes = Inputs.Themes.Add(BaseTheme, new(null, Tokens((BodyFont, new StyleFont(Font)))))
                .Add(Company, new(BaseTheme, Tokens((Accent, Navy), (HeadingFont, new StyleReference(BodyFont)))))
        };

        var original = Resolve(tree, inputs);
        Assert.Equal(Navy, At(original, "experience", HeadingColor).Value);
        Assert.Equal(Green, At(original, "project", HeadingColor).Value);
        var fork = tree with { Overrides = Tokens((Accent, Purple)) };
        var changed = Resolve(fork, inputs);
        Assert.Equal(Purple, At(changed, "experience", HeadingColor).Value);
        Assert.Equal(Green, At(changed, "project", HeadingColor).Value);
        Assert.Equal(Green, At(changed, "demo", HeadingColor).Value);
        Assert.Equal(Purple, At(changed, "demo", LinkColor).Value);
        Assert.Empty(changed.Styles[Id("demo")].Reset);
        Assert.Equal(new TokenSource(HeadingColor, StyleOrigin.Local, Node: Id("project")),
            Assert.Single(At(changed, "project", HeadingColor).Trace));
        Assert.Equal(new TokenSource(BodyFont, StyleOrigin.SavedTheme, BaseTheme, Id("doc")),
            At(changed, "experience", HeadingFont).Trace.Last());

        var reset = changed.Styles[Id("project")].Reset[HeadingColor];
        Assert.Null(reset.Issue);
        var inherited = Assert.IsType<EffectiveToken>(reset.Inherited);
        Assert.Equal(Purple, inherited.Value);
        Assert.Equal(new TokenSource(Accent, StyleOrigin.Resume, Node: Id("doc")), inherited.Trace.Last());
        var reapplied = fork.Change("project", node => node with { Overrides = node.Overrides.Remove(HeadingColor) });
        var afterReset = Resolve(reapplied, inputs);
        Assert.Equal(Purple, At(afterReset, "project", HeadingColor).Value);
        Assert.Equal(new StyleNumber(700), At(afterReset, "project", HeadingWeight).Value);
        Assert.DoesNotContain(HeadingColor, afterReset.Styles[Id("project")].Reset.Keys);

        var next = new StyleColor("#215739");
        Assert.Equal(next, At(Resolve(reapplied with { Overrides = Tokens((Accent, next)) }, inputs), "project", HeadingColor).Value);
        Assert.Equal(Navy, At(Resolve(tree, inputs), "experience", HeadingColor).Value);
    }

    [Fact]
    public void ScopedPresetUsesOnlyOwnDeclarationsUnlessReplacingAndPageGeometryStaysAtRoot()
    {
        var tree = Tree(("work", Record("employment-record", Employment, "role")),
            ("columns", Node("columns", "main", "scope")),
            ("main", Node("column")),
            ("scope", Node("theme-provider", "sidebar") with { Scope = new(Company) }),
            ("sidebar", Node("sidebar", "highlight")),
            ("highlight", Record("project-record", Project, "highlight")))
            .Change("body", _ => Node("stack", "work", "columns"));
        tree = tree with
        {
            Overrides = Tokens((Accent, Purple), (MarginTop, new StyleLength(20, StyleUnit.Mm))),
            PageOverrides = Tokens((MarginTop, new StyleLength(22, StyleUnit.Mm)))
        };
        var inputs = Inputs with
        {
            Themes = Inputs.Themes
                .Add(BaseTheme, new(null, Tokens((ItemGap, new StyleLength(9, StyleUnit.Mm)), (Accent, Green))))
                .Add(Company, new(BaseTheme, Tokens((HeadingColor, Navy), (MarginTop, new StyleLength(50, StyleUnit.Mm)))))
        };

        var overlay = Resolve(tree, inputs);
        Assert.Equal(Purple, At(overlay, "work", HeadingColor).Value);
        Assert.Equal(Navy, At(overlay, "highlight", HeadingColor).Value);
        Assert.Equal(Purple, At(overlay, "highlight", LinkColor).Value);
        Assert.Equal(new StyleLength(2, StyleUnit.Mm), At(overlay, "highlight", ItemGap).Value);
        Assert.Equal(new TokenSource(HeadingColor, StyleOrigin.Provider, Company, Id("scope")),
            Assert.Single(At(overlay, "highlight", HeadingColor).Trace));
        Assert.Equal(new StyleLength(22, StyleUnit.Mm), overlay.Page[MarginTop].Value);
        Assert.Equal(StyleOrigin.Page, Assert.Single(overlay.Page[MarginTop].Trace).Origin);
        Assert.False(overlay.Styles[Id("highlight")].Tokens.ContainsKey(MarginTop));

        var replaceTree = tree.Change("scope", node => node with { Scope = new(Company, Replace: true) });
        var replacement = Resolve(replaceTree, inputs);
        Assert.Equal(new StyleLength(9, StyleUnit.Mm), At(replacement, "highlight", ItemGap).Value);
        Assert.Equal(Green, At(replacement, "highlight", LinkColor).Value);
        Assert.Equal(Purple, At(replacement, "work", LinkColor).Value);
        Assert.Equal(overlay.Page[MarginTop].Value, replacement.Page[MarginTop].Value);
    }

    [Fact]
    public void ComponentDefaultsFillMissingRoleValuesAndResetIsScopedToOneDeclaration()
    {
        var body = new StyleLength(12, StyleUnit.Pt);
        var tree = Tree(("project", Record("project-record", Project, "main") with
        {
            Overrides = Tokens((BodySize, body), (HeadingSize, new StyleReference(BodySize)))
        }),
            ("experience", Record("employment-record", Employment, "role")));
        var inputs = Inputs with
        {
            ComponentDefaults = Inputs.ComponentDefaults
                .Add(new ComponentKey("project-record", 1), Tokens((BodySize, new StyleLength(11, StyleUnit.Pt))))
        };
        var resolved = Resolve(tree, inputs);
        Assert.Equal(body, At(resolved, "project", HeadingSize).Value);
        var reset = Assert.IsType<EffectiveToken>(resolved.Styles[Id("project")].Reset[BodySize].Inherited);
        Assert.Equal(new StyleLength(11, StyleUnit.Pt), reset.Value);
        Assert.Equal(StyleOrigin.ComponentDefault, Assert.Single(reset.Trace).Origin);
        Assert.Equal(new StyleLength(10.5m, StyleUnit.Pt), At(resolved, "experience", BodySize).Value);

        var explicitStyle = new StyleLength(13, StyleUnit.Pt);
        var updated = Resolve(tree with { Overrides = Tokens((BodySize, explicitStyle)) }, inputs);
        Assert.Equal(explicitStyle, updated.Styles[Id("project")].Reset[BodySize].Inherited?.Value);
    }

    [Fact]
    public void ReportsWholeReferenceAndThemeCyclesAndUnavailablePinnedVersions()
    {
        var tree = Tree();
        var styles = tree with { Overrides = Tokens((Accent, new StyleReference(HeadingColor))) };
        Assert.Equal([Accent, HeadingColor, Accent], Reject(styles, "TOKEN_CYCLE").TokenPath);
        var missingStyle = tree with { Overrides = Tokens((HeadingFont, new StyleReference(BodyFont))) };
        Assert.Equal([HeadingFont, BodyFont], Reject(missingStyle, "MISSING_TOKEN").TokenPath);

        var inputs = Inputs with
        {
            Themes = Inputs.Themes.Add(Company, new(BaseTheme, Tokens())).Add(BaseTheme, new(Company, Tokens()))
        };
        Assert.Equal([Company, BaseTheme, Company], Reject(tree with { Theme = Company }, "THEME_CYCLE", inputs).ThemePath);
        var missingVersion = Company with { Version = 1 };
        Assert.Equal([missingVersion], Reject(tree with { Theme = missingVersion }, "THEME_UNAVAILABLE", inputs).ThemePath);
    }

    [Fact]
    public void RejectsUnapprovedFontsUnsafeValuesAndLocallyOverriddenPageGeometry()
    {
        var tree = Tree(("spacer", Node("spacer")));
        Reject(tree with { Overrides = Tokens((BodyFont, new StyleFont(Font))) }, "FONT_UNAVAILABLE");
        Reject(tree with { Overrides = Tokens((Accent, new StyleColor("inherit"))) }, "INVALID_TOKEN");
        Reject(tree with { Overrides = Tokens((BodyColor, new StyleReference(BodySize))) }, "INVALID_TOKEN");
        Reject(tree with { Overrides = Tokens((BodySize, new StyleReference(ItemGap))) }, "INVALID_TOKEN");
        Reject(tree with { PageOverrides = Tokens((MarginTop, new StyleLength(20, StyleUnit.Pt))) }, "INVALID_TOKEN");
        Reject(tree with { PageOverrides = Tokens((MarginTop, new StyleLength(290, StyleUnit.Mm))) }, "INVALID_PAGE");
        var localPage = tree.Change("spacer", node => node with { Overrides = Tokens((Paper, new StylePaper(PaperSize.Letter))) });
        Assert.Equal(Id("spacer"), Reject(localPage, "TOKEN_SCOPE").Node);
    }

    private static EffectiveToken At(ResolvedDesign design, string node, StyleToken token) =>
        design.Styles[Id(node)].Tokens[token];

    private static ResolvedDesign Resolve(DesignTree tree, DesignInputs inputs)
    {
        var result = DesignResolver.Resolve(tree, inputs);
        Assert.Null(result.Issue);
        return Assert.IsType<ResolvedDesign>(result.Design);
    }

    private static DesignIssue Reject(DesignTree tree, string code, DesignInputs? inputs = null)
    {
        var result = DesignResolver.Resolve(tree, inputs ?? Inputs);
        Assert.Null(result.Design);
        var issue = Assert.IsType<DesignIssue>(result.Issue);
        Assert.Equal(code, issue.Code);
        return issue;
    }
}
