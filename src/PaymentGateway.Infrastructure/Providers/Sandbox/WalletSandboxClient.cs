using System.Net.Http.Json;
using PaymentGateway.Application.Exceptions;

namespace PaymentGateway.Infrastructure.Providers.Sandbox;

public sealed class WalletSandboxClient : IWalletSandboxClient
{
    private readonly HttpClient _httpClient;

    public WalletSandboxClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<SandboxAuthorizeResponse> AuthorizeAsync(
        SandboxAuthorizeRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxAuthorizeRequest, SandboxAuthorizeResponse>("/sandbox/wallet/authorize", request, cancellationToken);

    public Task<SandboxCaptureResponse> CaptureAsync(
        SandboxCaptureRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxCaptureRequest, SandboxCaptureResponse>("/sandbox/wallet/capture", request, cancellationToken);

    public Task<SandboxRefundResponse> RefundAsync(
        SandboxRefundRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxRefundRequest, SandboxRefundResponse>("/sandbox/wallet/refund", request, cancellationToken);

    private async Task<TResponse> PostAsync<TRequest, TResponse>(
        string path,
        TRequest request,
        CancellationToken cancellationToken)
    {
        using var response = await _httpClient.PostAsJsonAsync(path, request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new ProviderCommunicationException(
                "FakeWallet",
                $"Wallet sandbox returned {(int)response.StatusCode}: {body}");
        }

        var payload = await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken);
        return payload ?? throw new ProviderCommunicationException("FakeWallet", "Wallet sandbox returned an empty body.");
    }
}
