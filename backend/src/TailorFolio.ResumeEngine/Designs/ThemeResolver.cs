using System.Collections.Immutable;
using TailorFolio.Domain.Resumes;
using Declarations = System.Collections.Immutable.ImmutableDictionary<TailorFolio.ResumeEngine.Designs.StyleToken,
    TailorFolio.ResumeEngine.Designs.TokenAssignment>;

namespace TailorFolio.ResumeEngine.Designs;

internal sealed record TokenAssignment(StyleValue Value, TokenSource Source);

internal sealed class ThemeResolver(DesignTree design, ValidatedDesign tree, DesignInputs inputs)
{
    private const int MaxThemeVersions = 32;
    private static readonly Declarations SystemDefaults = TokenSchema.Defaults.ToImmutableDictionary(
        item => item.Key, item => new TokenAssignment(item.Value, new(item.Key, StyleOrigin.System)));
    private static readonly Declarations SystemStyles = SystemDefaults.RemoveRange(SystemDefaults.Keys.Where(TokenSchema.IsPage));
    private readonly ImmutableDictionary<NodeId, NodeStyle>.Builder styles = ImmutableDictionary.CreateBuilder<NodeId, NodeStyle>();

    private enum Scope { All, Page, Style, PresetStyle }
    private enum ThemeUse { Root, Overlay, Replace }

    internal DesignResult Resolve()
    {
        var root = SystemDefaults;
        var issue = ApplyTheme(ref root, design.Theme, ThemeUse.Root, design.Root) ??
            Apply(ref root, design.Overrides, StyleOrigin.Resume, Scope.All, design.Root) ??
            Apply(ref root, design.PageOverrides, StyleOrigin.Page, Scope.Page, design.Root);
        if (issue is not null) return new(null, issue);
        var pageDeclarations = root.RemoveRange(root.Keys.Where(token => !TokenSchema.IsPage(token)));
        var (page, pageIssue) = ResolveTokens(pageDeclarations, design.Root);
        if (pageIssue is not null) return new(null, pageIssue);
        if (!PageFits(page))
            return new(null, new("INVALID_PAGE", "Leave a positive page body after margins and reservations.", design.Root));

        var rootStyles = root.RemoveRange(pageDeclarations.Keys);
        var (resolvedRoot, rootIssue) = ResolveTokens(rootStyles, design.Root);
        if (rootIssue is not null) return new(null, rootIssue);
        var inherited = new NodeStyle(resolvedRoot, ImmutableDictionary<StyleToken, ResetChoice>.Empty);
        issue = Visit(design.Root, rootStyles, inherited);
        if (issue is not null) return new(null, issue);
        foreach (var unplaced in design.Unplaced)
        {
            issue = Visit(unplaced, rootStyles, inherited);
            if (issue is not null) return new(null, issue);
        }
        return new(new(tree, page, styles.ToImmutable()), null);
    }

    private DesignIssue? Visit(NodeId id, Declarations inherited, NodeStyle parentStyle)
    {
        var node = tree.Nodes[id];
        var current = inherited;
        if (node.Scope is { } scope)
        {
            if (scope.Replace && scope.Preset is null)
                return new("THEME_UNAVAILABLE", "Choose a pinned theme for subtree replacement.", id);
            var scopeIssue = ApplyTheme(ref current, scope.Preset, scope.Replace ? ThemeUse.Replace : ThemeUse.Overlay, id);
            if (scopeIssue is not null) return scopeIssue;
        }
        if (inputs.ComponentDefaults.TryGetValue(node.Component, out var defaults))
        {
            var defaultIssue = Apply(ref current, defaults, StyleOrigin.ComponentDefault, Scope.Style, id);
            if (defaultIssue is not null) return defaultIssue;
        }
        var beforeLocal = current;
        var issue = Apply(ref current, node.Overrides, StyleOrigin.Local, Scope.Style, id);
        if (issue is not null) return issue;

        var style = parentStyle;
        if (current != inherited)
        {
            var (effective, resolutionIssue) = ResolveTokens(current, id);
            if (resolutionIssue is not null) return resolutionIssue;
            style = new(effective, ResetVersions(node.Overrides.Keys, id, current, beforeLocal));
        }
        else if (!style.Reset.IsEmpty) style = style with { Reset = ImmutableDictionary<StyleToken, ResetChoice>.Empty };

        styles.Add(id, style);
        foreach (var child in node.Children)
        {
            issue = Visit(child.Node, current, style);
            if (issue is not null) return issue;
        }
        return null;
    }

    private static ImmutableDictionary<StyleToken, ResetChoice> ResetVersions(IEnumerable<StyleToken> keys, NodeId node,
        Declarations current, Declarations beforeLocal)
    {
        var choices = ImmutableDictionary.CreateBuilder<StyleToken, ResetChoice>();
        foreach (var token in keys)
        {
            var reset = beforeLocal.TryGetValue(token, out var inherited)
                ? current.SetItem(token, inherited) : current.Remove(token);
            var (resolved, issue) = ResolveTokens(reset, node);
            choices.Add(token, new(resolved.GetValueOrDefault(token), issue));
        }
        return choices.ToImmutable();
    }

    private DesignIssue? ApplyTheme(ref Declarations current, ThemeKey? key, ThemeUse use, NodeId node)
    {
        if (key is null) return null;
        var chain = new List<(ThemeKey Key, ThemeVersion Version)>();
        var seen = new HashSet<ThemeKey>();
        var cursor = key;
        while (cursor is not null)
        {
            if (!seen.Add(cursor))
                return ThemeIssue("THEME_CYCLE", "Remove the recursive base theme.", node, chain, cursor);
            if (chain.Count >= MaxThemeVersions)
                return ThemeIssue("THEME_LIMIT", "Shorten the base theme chain.", node, chain, cursor);
            if (cursor.Version <= 0 || string.IsNullOrWhiteSpace(cursor.Id) || !inputs.Themes.TryGetValue(cursor, out var theme))
                return ThemeIssue("THEME_UNAVAILABLE", "Choose an authorized theme version.", node, chain, cursor);
            chain.Add((cursor, theme));
            cursor = theme.Base;
        }
        if (use == ThemeUse.Replace) current = SystemStyles;
        var origin = use == ThemeUse.Root ? StyleOrigin.SavedTheme : StyleOrigin.Provider;
        var scope = use == ThemeUse.Root ? Scope.All : Scope.PresetStyle;
        for (var index = chain.Count - 1; index >= 0; index--)
        {
            var (version, theme) = chain[index];
            // An overlay uses the preset's own declarations. Its base still has to be a valid dependency.
            var target = current;
            var issue = Apply(ref target, theme.Tokens, origin, scope, node, version);
            if (issue is not null) return issue;
            if (use != ThemeUse.Overlay || index == 0) current = target;
        }
        return null;
    }

    private DesignIssue? Apply(ref Declarations current, ImmutableDictionary<StyleToken, StyleValue> values,
        StyleOrigin origin, Scope scope, NodeId node, ThemeKey? theme = null)
    {
        foreach (var (token, value) in values.OrderBy(item => item.Key))
        {
            var page = TokenSchema.IsPage(token);
            if (scope == Scope.Page && !page || scope == Scope.Style && page)
                return TokenIssue("TOKEN_SCOPE", "Change page geometry in the document settings.", node, [token]);
            if (!TokenSchema.Accepts(token, value))
                return TokenIssue("INVALID_TOKEN", "Use the declared token type, unit and range.", node, [token]);
            if (value is StyleFont font && !inputs.Fonts.Contains(font.Face))
                return TokenIssue("FONT_UNAVAILABLE", "Choose an authorized font face version.", node, [token]);
            if (scope == Scope.PresetStyle && page) continue;
            if (origin == StyleOrigin.ComponentDefault && current.TryGetValue(token, out var prior) &&
                prior.Source.Origin != StyleOrigin.System) continue;
            current = current.SetItem(token, new(value, new(token, origin, theme, node)));
        }
        return null;
    }

    private static (ImmutableDictionary<StyleToken, EffectiveToken> Tokens, DesignIssue? Issue) ResolveTokens(Declarations declarations,
        NodeId node)
    {
        var values = ImmutableDictionary.CreateBuilder<StyleToken, EffectiveToken>();
        var path = new List<StyleToken>();
        foreach (var token in declarations.Keys.Order())
        {
            var issue = Resolve(token);
            if (issue is not null) return (ImmutableDictionary<StyleToken, EffectiveToken>.Empty, issue);
        }
        return (values.ToImmutable(), null);

        DesignIssue? Resolve(StyleToken token)
        {
            if (values.ContainsKey(token)) return null;
            if (path.Contains(token)) return TokenIssue("TOKEN_CYCLE", "Remove the recursive token reference.", node, [.. path, token]);
            if (!declarations.TryGetValue(token, out var declaration))
                return TokenIssue("MISSING_TOKEN", "Choose a reference declared in this scope.", node, [.. path, token]);
            path.Add(token);
            if (declaration.Value is StyleReference reference)
            {
                var issue = Resolve(reference.Token);
                if (issue is not null) return issue;
                var inherited = values[reference.Token];
                if (!TokenSchema.Accepts(token, inherited.Value))
                    return TokenIssue("INVALID_TOKEN", "Use a referenced value within this token's range.", node, [.. path, reference.Token]);
                values.Add(token, inherited with { Trace = inherited.Trace.Insert(0, declaration.Source) });
            }
            else values.Add(token, new(declaration.Value, [declaration.Source]));
            path.RemoveAt(path.Count - 1);
            return null;
        }
    }

    private static bool PageFits(ImmutableDictionary<StyleToken, EffectiveToken> page)
    {
        var (width, height) = page[StyleToken.Paper].Value is StylePaper(PaperSize.A4)
            ? (210m, 297m) : (215.9m, 279.4m);
        if (page[StyleToken.Orientation].Value is StyleOrientation(PageOrientation.Landscape))
            (width, height) = (height, width);
        return Size(StyleToken.MarginLeft, StyleToken.MarginRight) < width &&
            Size(StyleToken.MarginTop, StyleToken.MarginBottom, StyleToken.HeaderReserve, StyleToken.FooterReserve) < height;

        decimal Size(params StyleToken[] tokens) => tokens.Select(token => page[token].Value).OfType<StyleLength>().Sum(length => length.Value);
    }

    private static DesignIssue TokenIssue(string code, string message, NodeId node, ImmutableArray<StyleToken> path) =>
        new(code, message, node) { TokenPath = path };

    private static DesignIssue ThemeIssue(string code, string message, NodeId node,
        List<(ThemeKey Key, ThemeVersion Version)> chain, ThemeKey next) =>
        new(code, message, node) { ThemePath = [.. chain.Select(entry => entry.Key), next] };
}
