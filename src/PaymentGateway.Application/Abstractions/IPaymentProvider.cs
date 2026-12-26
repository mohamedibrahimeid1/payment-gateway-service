using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Abstractions;

public sealed record ProviderAuthorizationRequest(
    Guid PaymentId,
    decimal Amount,
    string Currency,
    string PaymentToken,
    string CustomerEmail,
    string MerchantReference);

public sealed record ProviderAuthorizationResult(
    bool Succeeded,
    string? ProviderTransactionId,
    string? FailureReason);

public sealed record ProviderCaptureRequest(
    Guid PaymentId,
    string ProviderTransactionId,
    decimal Amount,
    string Currency);

public sealed record ProviderCaptureResult(
    bool Succeeded,
    string? FailureReason);

public sealed record ProviderRefundRequest(
    Guid PaymentId,
    string ProviderTransactionId,
    decimal Amount,
    string Currency);

public sealed record ProviderRefundResult(
    bool Succeeded,
    string? ProviderRefundId,
    string? FailureReason);

public interface IPaymentProvider
{
    string Name { get; }

    PaymentMethod SupportedMethod { get; }

    Task<ProviderAuthorizationResult> AuthorizeAsync(
        ProviderAuthorizationRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderCaptureResult> CaptureAsync(
        ProviderCaptureRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderRefundResult> RefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default);
}
