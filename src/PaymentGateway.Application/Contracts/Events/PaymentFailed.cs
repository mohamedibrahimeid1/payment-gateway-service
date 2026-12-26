namespace PaymentGateway.Application.Contracts.Events;

public sealed record PaymentFailed(
    Guid PaymentId,
    string MerchantReference,
    decimal Amount,
    string Currency,
    string ProviderName,
    string Reason,
    DateTimeOffset FailedAt);
