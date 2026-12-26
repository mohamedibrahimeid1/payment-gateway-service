using PaymentGateway.Application.Abstractions;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Infrastructure.Providers.Sandbox;

namespace PaymentGateway.Infrastructure.Providers;

public sealed class FakeWalletProvider : IPaymentProvider
{
    public const string ProviderName = "FakeWallet";

    private readonly IWalletSandboxClient _client;

    public FakeWalletProvider(IWalletSandboxClient client)
    {
        _client = client;
    }

    public string Name => ProviderName;

    public PaymentMethod SupportedMethod => PaymentMethod.Wallet;

    public async Task<ProviderAuthorizationResult> AuthorizeAsync(
        ProviderAuthorizationRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _client.AuthorizeAsync(
            new SandboxAuthorizeRequest(
                request.PaymentId,
                request.Amount,
                request.Currency,
                request.PaymentToken,
                request.CustomerEmail,
                request.MerchantReference),
            cancellationToken);

        return new ProviderAuthorizationResult(response.Succeeded, response.TransactionId, response.FailureReason);
    }

    public async Task<ProviderCaptureResult> CaptureAsync(
        ProviderCaptureRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _client.CaptureAsync(
            new SandboxCaptureRequest(request.PaymentId, request.ProviderTransactionId, request.Amount, request.Currency),
            cancellationToken);

        return new ProviderCaptureResult(response.Succeeded, response.FailureReason);
    }

    public async Task<ProviderRefundResult> RefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _client.RefundAsync(
            new SandboxRefundRequest(request.PaymentId, request.ProviderTransactionId, request.Amount, request.Currency),
            cancellationToken);

        return new ProviderRefundResult(response.Succeeded, response.RefundId, response.FailureReason);
    }
}
