namespace PaymentGateway.Infrastructure.Options;

public sealed class SandboxOptions
{
    public const string SectionName = "Sandbox";

    public string CardBaseUrl { get; set; } = "http://localhost:5080";
    public string WalletBaseUrl { get; set; } = "http://localhost:5080";
    public string CardWebhookSecret { get; set; } = "sandbox-card-webhook-secret";
    public string WalletWebhookSecret { get; set; } = "sandbox-wallet-webhook-secret";
    public int TimeoutSeconds { get; set; } = 10;
}
