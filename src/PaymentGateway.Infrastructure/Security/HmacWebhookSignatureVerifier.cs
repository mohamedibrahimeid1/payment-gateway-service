using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Infrastructure.Options;

namespace PaymentGateway.Infrastructure.Security;

public sealed class HmacWebhookSignatureVerifier : IWebhookSignatureVerifier
{
    private readonly SandboxOptions _options;

    public HmacWebhookSignatureVerifier(IOptions<SandboxOptions> options)
    {
        _options = options.Value;
    }

    public bool Verify(string providerName, string rawBody, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        var secret = ResolveSecret(providerName);
        if (secret is null)
        {
            return false;
        }

        var provided = signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)
            ? signatureHeader["sha256=".Length..]
            : signatureHeader;

        var computed = ComputeHex(secret, rawBody);
        var providedBytes = Encoding.UTF8.GetBytes(provided.Trim().ToLowerInvariant());
        var computedBytes = Encoding.UTF8.GetBytes(computed);

        return providedBytes.Length == computedBytes.Length
               && CryptographicOperations.FixedTimeEquals(providedBytes, computedBytes);
    }

    public static string ComputeHex(string secret, string rawBody)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(rawBody));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private string? ResolveSecret(string providerName) =>
        providerName.Trim().ToLowerInvariant() switch
        {
            "fakecard" or "card" => _options.CardWebhookSecret,
            "fakewallet" or "wallet" => _options.WalletWebhookSecret,
            _ => null
        };
}
