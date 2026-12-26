using FluentAssertions;
using Microsoft.Extensions.Options;
using PaymentGateway.Infrastructure.Options;
using PaymentGateway.Infrastructure.Security;

namespace PaymentGateway.UnitTests.Infrastructure;

public sealed class HmacWebhookSignatureVerifierTests
{
    private readonly HmacWebhookSignatureVerifier _verifier = new(
        Microsoft.Extensions.Options.Options.Create(new SandboxOptions
        {
            CardWebhookSecret = "card-secret",
            WalletWebhookSecret = "wallet-secret"
        }));

    [Fact]
    public void Valid_card_signature_is_accepted()
    {
        const string body = """{"eventId":"evt_1"}""";
        var signature = "sha256=" + HmacWebhookSignatureVerifier.ComputeHex("card-secret", body);

        _verifier.Verify("FakeCard", body, signature).Should().BeTrue();
    }

    [Fact]
    public void Tampered_body_is_rejected()
    {
        const string body = """{"eventId":"evt_1"}""";
        var signature = "sha256=" + HmacWebhookSignatureVerifier.ComputeHex("card-secret", body);

        _verifier.Verify("FakeCard", """{"eventId":"evt_2"}""", signature).Should().BeFalse();
    }

    [Fact]
    public void Missing_signature_is_rejected()
    {
        _verifier.Verify("FakeCard", "{}", null).Should().BeFalse();
    }

    [Fact]
    public void Wallet_secret_is_not_accepted_for_card_provider()
    {
        const string body = """{"eventId":"evt_1"}""";
        var signature = "sha256=" + HmacWebhookSignatureVerifier.ComputeHex("wallet-secret", body);

        _verifier.Verify("card", body, signature).Should().BeFalse();
    }
}
