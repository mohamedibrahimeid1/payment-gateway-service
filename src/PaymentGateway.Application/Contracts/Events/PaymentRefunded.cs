namespace PaymentGateway.Application.Contracts.Events;

public sealed record PaymentRefunded(
    Guid PaymentId,
    Guid RefundId,
    string MerchantReference,
    decimal RefundAmount,
    decimal TotalRefundedAmount,
    string Currency,
    string ProviderName,
    bool FullyRefunded,
    DateTimeOffset RefundedAt);
