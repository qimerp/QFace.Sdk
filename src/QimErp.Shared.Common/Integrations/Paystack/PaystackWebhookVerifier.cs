using System.Security.Cryptography;
using System.Text;

namespace QimErp.Shared.Common.Integrations.Paystack;

public static class PaystackWebhookVerifier
{
    public static bool VerifySignature(ReadOnlySpan<byte> rawBody, string? signatureHeader, string? webhookSecret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(webhookSecret))
            return false;

        byte[] provided;
        try
        {
            provided = Convert.FromHexString(signatureHeader.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        var secretBytes = Encoding.UTF8.GetBytes(webhookSecret);
        var computed = HMACSHA512.HashData(secretBytes, rawBody);
        return CryptographicOperations.FixedTimeEquals(computed, provided);
    }

    public static bool VerifySignature(string rawBody, string? signatureHeader, string? webhookSecret) =>
        VerifySignature(Encoding.UTF8.GetBytes(rawBody), signatureHeader, webhookSecret);

    public static string MaskAccount(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "****";
        var trimmed = value.Trim();
        return trimmed.Length <= 4 ? "****" : $"****{trimmed[^4..]}";
    }

    public static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    public static decimal FromMinorUnits(long minorUnits) => minorUnits / 100m;

    public static string HashAccountLookupKey(string countryCode, string bankCode, string normalizedAccountNumber)
    {
        var input = $"{countryCode.Trim().ToUpperInvariant()}:{bankCode.Trim().ToUpperInvariant()}:{normalizedAccountNumber}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
    }

    public static bool NamesRoughlyMatch(string? expectedName, string? resolvedName)
    {
        var expectedTokens = Tokenize(expectedName);
        var resolvedTokens = Tokenize(resolvedName);
        if (expectedTokens.Count == 0 || resolvedTokens.Count == 0)
            return false;

        var overlap = expectedTokens.Count(token => resolvedTokens.Contains(token));
        var threshold = Math.Min(2, Math.Min(expectedTokens.Count, resolvedTokens.Count));
        return overlap >= threshold;
    }

    private static HashSet<string> Tokenize(string? name)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(name)) return tokens;
        foreach (var raw in name.Split([' ', '-', ',', '.', '\'', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            var clean = new string(raw.Where(char.IsLetterOrDigit).ToArray());
            if (clean.Length >= 2)
                tokens.Add(clean);
        }
        return tokens;
    }
}
