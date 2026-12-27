using System.Net.Mail;

namespace TailorFolio.ResumeEngine.Documents;

public static class DocumentDestinations
{
    public static string? Web(string value)
    {
        if (value.Length > 2048 || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '\\') ||
            !(value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Host.Length == 0 || uri.UserInfo.Length != 0)
            return null;

        // Reject userinfo even when the supplied username is empty.
        var authority = value.AsSpan((value.IndexOf(':') + 3)..);
        var end = authority.IndexOfAny('/', '?', '#');
        if ((end >= 0 ? authority[..end] : authority).Contains('@')) return null;
        return uri.AbsoluteUri;
    }

    public static bool IsDirectContact(string value) =>
        value.StartsWith("mailto:", StringComparison.Ordinal) && Email(Uri.UnescapeDataString(value[7..])) == value ||
        value.StartsWith("tel:", StringComparison.Ordinal) && Phone(value[4..]) == value;

    internal static string? Email(string value)
    {
        if (value.Length > 254 || value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c is '?' or '#' or '%') ||
            !MailAddress.TryCreate(value, out var address) || address.Address != value)
            return null;
        return "mailto:" + Uri.EscapeDataString(address.User) + "@" + Uri.EscapeDataString(address.Host);
    }

    internal static string? Phone(string value)
    {
        var international = value.StartsWith('+');
        var number = international ? value[1..] : value;
        if (number.Length > 40 ||
            number.Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-' or '(' or ')' or '.'))) return null;
        var digits = new string([.. number.Where(char.IsAsciiDigit)]);
        return digits.Length is >= 3 and <= 15 ? "tel:" + (international ? "+" : "") + digits : null;
    }
}
