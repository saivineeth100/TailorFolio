using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using TailorFolio.Application.Distribution;

namespace TailorFolio.Public.Measurement;

public sealed class PdfLinkTokens(IDataProtectionProvider protection) : IPdfLinkTokens
{
    private readonly IDataProtector protector = protection.CreateProtector("TailorFolio.PdfLink.v1");

    public string Protect(PdfLinkTicket ticket) => protector.Protect(JsonSerializer.Serialize(ticket));

    public PdfLinkTicket? Read(string token) => MeasurementTickets.Read<PdfLinkTicket>(token, protector);
}

internal static class MeasurementTickets
{
    private const int MaxProofLength = 4096;

    internal static T? Read<T>(string? value, IDataProtector protector) where T : class
    {
        if (value is not { Length: > 0 and <= MaxProofLength }) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(value));
        }
        catch (Exception error) when (error is CryptographicException or FormatException or JsonException)
        {
            return null;
        }
    }
}
