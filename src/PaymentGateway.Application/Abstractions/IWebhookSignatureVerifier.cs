namespace PaymentGateway.Application.Abstractions;

public interface IWebhookSignatureVerifier
{
    bool Verify(string providerName, string rawBody, string? signatureHeader);
}
