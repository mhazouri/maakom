using System.Security.Cryptography;
using System.Text;

namespace Maakom.Integrations;

/// <summary>
/// HMAC-SHA256 webhook signing shared by the platform and simulated external systems.
/// Header format: <c>X-Maakom-Signature: t={unixSeconds},v1={hex}</c>, signed payload = "{t}.{body}".
/// A timestamp tolerance prevents replay of captured requests.
/// </summary>
public static class WebhookSignature
{
    public const string HeaderName = "X-Maakom-Signature";
    public const string EventIdHeader = "X-Maakom-Event-Id";
    public const string IdempotencyHeader = "Idempotency-Key";
    public const string CorrelationHeader = "X-Correlation-Id";

    public static string Create(string secret, string body, DateTimeOffset timestamp)
    {
        var t = timestamp.ToUnixTimeSeconds();
        return $"t={t},v1={ComputeHex(secret, $"{t}.{body}")}";
    }

    public static bool Verify(string secret, string body, string? header, DateTimeOffset now, TimeSpan tolerance, out string? failure)
    {
        failure = null;
        if (string.IsNullOrWhiteSpace(header))
        {
            failure = "missing signature";
            return false;
        }

        long? t = null;
        string? v1 = null;
        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0] == "t" && long.TryParse(kv[1], out var ts)) t = ts;
            if (kv[0] == "v1") v1 = kv[1];
        }

        if (t is null || v1 is null)
        {
            failure = "malformed signature";
            return false;
        }

        var sent = DateTimeOffset.FromUnixTimeSeconds(t.Value);
        if ((now - sent).Duration() > tolerance)
        {
            failure = "signature timestamp outside tolerance";
            return false;
        }

        var expected = ComputeHex(secret, $"{t}.{body}");
        var ok = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(v1));
        if (!ok) failure = "signature mismatch";
        return ok;
    }

    private static string ComputeHex(string secret, string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}
