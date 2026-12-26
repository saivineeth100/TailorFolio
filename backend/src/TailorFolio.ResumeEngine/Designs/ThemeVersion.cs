using System.Collections.Immutable;
using System.Text.Json.Serialization;
using TailorFolio.Domain.Resumes;

namespace TailorFolio.ResumeEngine.Designs;

public sealed record ThemeKey(string Id, int Version);
public sealed record ThemeScope(ThemeKey? Preset, bool Replace = false);
public sealed record FontFaceKey(string Id, int Version);

public enum StyleToken
{
    Accent, Surface, BodyColor, HeadingColor, LinkColor, MutedColor, RuleColor,
    BodyFont, HeadingFont, BodySize, HeadingSize, BodyWeight, HeadingWeight, LineHeight,
    ItemGap, SectionGap, ColumnGap, BlockInset, RuleWidth, BorderRadius, IconSize, BulletMarker, LinkDecoration,
    Paper, Orientation, MarginTop, MarginRight, MarginBottom, MarginLeft, HeaderReserve, FooterReserve
}

public enum StyleUnit { Mm, Pt, Em }
public enum PaperSize { A4, Letter }
public enum PageOrientation { Portrait, Landscape }
public enum BulletMarker { Disc, Circle, Square }

[JsonDerivedType(typeof(StyleColor), "color")]
[JsonDerivedType(typeof(StyleFont), "font")]
[JsonDerivedType(typeof(StyleLength), "length")]
[JsonDerivedType(typeof(StyleNumber), "number")]
[JsonDerivedType(typeof(StylePaper), "paper")]
[JsonDerivedType(typeof(StyleOrientation), "orientation")]
[JsonDerivedType(typeof(StyleBullet), "bullet")]
[JsonDerivedType(typeof(StyleUnderline), "underline")]
[JsonDerivedType(typeof(StyleReference), "reference")]
public abstract record StyleValue;
public sealed record StyleColor(string Hex) : StyleValue;
public sealed record StyleFont(FontFaceKey Face) : StyleValue;
public sealed record StyleLength(decimal Value, StyleUnit Unit) : StyleValue;
public sealed record StyleNumber(decimal Value) : StyleValue;
public sealed record StylePaper(PaperSize Size) : StyleValue;
public sealed record StyleOrientation(PageOrientation Orientation) : StyleValue;
public sealed record StyleBullet(BulletMarker Marker) : StyleValue;
public sealed record StyleUnderline(bool Enabled) : StyleValue;
public sealed record StyleReference(StyleToken Token) : StyleValue;

public sealed record ThemeVersion(ThemeKey? Base, ImmutableDictionary<StyleToken, StyleValue> Tokens)
{
    internal static readonly ImmutableDictionary<StyleToken, StyleValue> EmptyTokens =
        ImmutableDictionary<StyleToken, StyleValue>.Empty;
}

public enum StyleOrigin { System, SavedTheme, Resume, Provider, ComponentDefault, Local, Page }

public sealed record TokenSource(StyleToken Token, StyleOrigin Origin, ThemeKey? Theme = null, NodeId? Node = null);
public sealed record EffectiveToken(StyleValue Value, ImmutableArray<TokenSource> Trace);
public sealed record ResetChoice(EffectiveToken? Inherited, DesignIssue? Issue);
public sealed record NodeStyle(
    ImmutableDictionary<StyleToken, EffectiveToken> Tokens,
    ImmutableDictionary<StyleToken, ResetChoice> Reset);
