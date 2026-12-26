using System.Collections.Immutable;

namespace TailorFolio.ResumeEngine.Designs;

internal static class TokenSchema
{
    private enum Kind { Unknown, Color, Font, Length, Number, Paper, Orientation, Bullet, Underline }

    internal static readonly ImmutableDictionary<StyleToken, StyleValue> Defaults =
        new Dictionary<StyleToken, StyleValue>
        {
            [StyleToken.Accent] = new StyleColor("#244A82"),
            [StyleToken.Surface] = new StyleColor("#FFFFFF"),
            [StyleToken.BodyColor] = new StyleColor("#202B38"),
            [StyleToken.HeadingColor] = new StyleReference(StyleToken.Accent),
            [StyleToken.LinkColor] = new StyleReference(StyleToken.Accent),
            [StyleToken.MutedColor] = new StyleColor("#545F70"),
            [StyleToken.RuleColor] = new StyleReference(StyleToken.Accent),
            [StyleToken.BodySize] = new StyleLength(10.5m, StyleUnit.Pt),
            [StyleToken.HeadingSize] = new StyleLength(14, StyleUnit.Pt),
            [StyleToken.BodyWeight] = new StyleNumber(400),
            [StyleToken.HeadingWeight] = new StyleNumber(600),
            [StyleToken.LineHeight] = new StyleNumber(1.35m),
            [StyleToken.ItemGap] = new StyleLength(2, StyleUnit.Mm),
            [StyleToken.SectionGap] = new StyleLength(4, StyleUnit.Mm),
            [StyleToken.ColumnGap] = new StyleLength(6, StyleUnit.Mm),
            [StyleToken.BlockInset] = new StyleLength(0, StyleUnit.Mm),
            [StyleToken.RuleWidth] = new StyleLength(0.5m, StyleUnit.Pt),
            [StyleToken.BorderRadius] = new StyleLength(0, StyleUnit.Mm),
            [StyleToken.IconSize] = new StyleLength(10, StyleUnit.Pt),
            [StyleToken.BulletMarker] = new StyleBullet(BulletMarker.Disc),
            [StyleToken.LinkDecoration] = new StyleUnderline(true),
            [StyleToken.Paper] = new StylePaper(PaperSize.A4),
            [StyleToken.Orientation] = new StyleOrientation(PageOrientation.Portrait),
            [StyleToken.MarginTop] = new StyleLength(15, StyleUnit.Mm),
            [StyleToken.MarginRight] = new StyleLength(15, StyleUnit.Mm),
            [StyleToken.MarginBottom] = new StyleLength(15, StyleUnit.Mm),
            [StyleToken.MarginLeft] = new StyleLength(15, StyleUnit.Mm),
            [StyleToken.HeaderReserve] = new StyleLength(0, StyleUnit.Mm),
            [StyleToken.FooterReserve] = new StyleLength(0, StyleUnit.Mm)
        }.ToImmutableDictionary();

    internal static bool IsPage(StyleToken token) => token is >= StyleToken.Paper and <= StyleToken.FooterReserve;

    internal static bool Accepts(StyleToken token, StyleValue value) => value switch
    {
        StyleReference reference => Type(token) != Kind.Unknown && Type(token) == Type(reference.Token) &&
            IsPage(token) == IsPage(reference.Token),
        StyleColor { Hex: { Length: 7 } hex } => Type(token) == Kind.Color && hex[0] == '#' &&
            hex.Skip(1).All(Uri.IsHexDigit),
        StyleFont { Face: { Version: > 0 } face } => Type(token) == Kind.Font && !string.IsNullOrWhiteSpace(face.Id),
        StyleLength length => Type(token) == Kind.Length && ValidLength(token, length),
        StyleNumber number => Type(token) == Kind.Number && (token == StyleToken.LineHeight
            ? number.Value is >= 1 and <= 3 : number.Value is >= 100 and <= 900 && number.Value % 100 == 0),
        StylePaper paper => token == StyleToken.Paper && Enum.IsDefined(paper.Size),
        StyleOrientation page => token == StyleToken.Orientation && Enum.IsDefined(page.Orientation),
        StyleBullet bullet => token == StyleToken.BulletMarker && Enum.IsDefined(bullet.Marker),
        StyleUnderline => token == StyleToken.LinkDecoration,
        _ => false
    };

    private static bool ValidLength(StyleToken token, StyleLength length) => token switch
    {
        StyleToken.BodySize or StyleToken.HeadingSize => length is { Unit: StyleUnit.Pt, Value: >= 4 and <= 96 },
        >= StyleToken.MarginTop and <= StyleToken.FooterReserve => length is { Unit: StyleUnit.Mm, Value: >= 0 and <= 297 },
        _ => length.Unit switch
        {
            StyleUnit.Em => length.Value is >= 0 and <= 12,
            StyleUnit.Mm or StyleUnit.Pt => length.Value is >= 0 and <= 120,
            _ => false
        }
    };

    private static Kind Type(StyleToken token) => token switch
    {
        >= StyleToken.Accent and <= StyleToken.RuleColor => Kind.Color,
        StyleToken.BodyFont or StyleToken.HeadingFont => Kind.Font,
        StyleToken.BodySize or StyleToken.HeadingSize or
            >= StyleToken.ItemGap and <= StyleToken.IconSize or
            >= StyleToken.MarginTop and <= StyleToken.FooterReserve => Kind.Length,
        StyleToken.BodyWeight or StyleToken.HeadingWeight or StyleToken.LineHeight => Kind.Number,
        StyleToken.Paper => Kind.Paper,
        StyleToken.Orientation => Kind.Orientation,
        StyleToken.BulletMarker => Kind.Bullet,
        StyleToken.LinkDecoration => Kind.Underline,
        _ => Kind.Unknown
    };
}
