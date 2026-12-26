namespace PaymentGateway.Application.Contracts.Events;

public sealed record PaymentCompleted(
    Guid PaymentId,
    string MerchantReference,
    decimal Amount,
    string Currency,
    string ProviderName,
    string ProviderTransactionId,
    DateTimeOffset CompletedAt);
