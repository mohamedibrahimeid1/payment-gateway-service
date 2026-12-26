namespace PaymentGateway.Infrastructure.Providers.Sandbox;

public interface IWalletSandboxClient
{
    Task<SandboxAuthorizeResponse> AuthorizeAsync(SandboxAuthorizeRequest request, CancellationToken cancellationToken = default);

    Task<SandboxCaptureResponse> CaptureAsync(SandboxCaptureRequest request, CancellationToken cancellationToken = default);

    Task<SandboxRefundResponse> RefundAsync(SandboxRefundRequest request, CancellationToken cancellationToken = default);
}
