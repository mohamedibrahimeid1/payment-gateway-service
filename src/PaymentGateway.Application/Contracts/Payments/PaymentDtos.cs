using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Contracts.Payments;

public sealed record RefundDto(
    Guid Id,
    decimal Amount,
    string Currency,
    string ProviderRefundId,
    DateTimeOffset CreatedAt);

public sealed record PaymentDto(
    Guid Id,
    string MerchantReference,
    decimal Amount,
    decimal CapturedAmount,
    decimal RefundedAmount,
    string Currency,
    PaymentMethod Method,
    PaymentStatus Status,
    string ProviderName,
    string? ProviderTransactionId,
    string? FailureReason,
    string CustomerEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<RefundDto> Refunds);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);
