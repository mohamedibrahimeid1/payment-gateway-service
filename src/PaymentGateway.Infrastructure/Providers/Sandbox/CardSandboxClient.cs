using System.Net.Http.Json;
using PaymentGateway.Application.Exceptions;

namespace PaymentGateway.Infrastructure.Providers.Sandbox;

public sealed class CardSandboxClient : ICardSandboxClient
{
    private readonly HttpClient _httpClient;

    public CardSandboxClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<SandboxAuthorizeResponse> AuthorizeAsync(
        SandboxAuthorizeRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxAuthorizeRequest, SandboxAuthorizeResponse>("/sandbox/card/authorize", request, cancellationToken);

    public Task<SandboxCaptureResponse> CaptureAsync(
        SandboxCaptureRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxCaptureRequest, SandboxCaptureResponse>("/sandbox/card/capture", request, cancellationToken);

    public Task<SandboxRefundResponse> RefundAsync(
        SandboxRefundRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<SandboxRefundRequest, SandboxRefundResponse>("/sandbox/card/refund", request, cancellationToken);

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
                "FakeCard",
                $"Card sandbox returned {(int)response.StatusCode}: {body}");
        }

        var payload = await response.Content.ReadFromJsonAsync<TResponse>(cancellationToken: cancellationToken);
        return payload ?? throw new ProviderCommunicationException("FakeCard", "Card sandbox returned an empty body.");
    }
}
