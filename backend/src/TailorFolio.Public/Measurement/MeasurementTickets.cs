using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace TailorFolio.Public.Measurement;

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
