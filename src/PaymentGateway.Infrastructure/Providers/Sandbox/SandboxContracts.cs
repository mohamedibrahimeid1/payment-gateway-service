namespace PaymentGateway.Infrastructure.Providers.Sandbox;

public sealed record SandboxAuthorizeRequest(
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string PaymentToken,
    string CustomerEmail,
    string MerchantReference);

public sealed record SandboxAuthorizeResponse(
    bool Succeeded,
    string? TransactionId,
    string? FailureReason);

public sealed record SandboxCaptureRequest(
    Guid PaymentId,
    string TransactionId,
    decimal Amount,
    string Currency);

public sealed record SandboxCaptureResponse(
    bool Succeeded,
    string? FailureReason);

public sealed record SandboxRefundRequest(
    Guid PaymentId,
    string TransactionId,
    decimal Amount,
    string Currency);

public sealed record SandboxRefundResponse(
    bool Succeeded,
    string? RefundId,
    string? FailureReason);
