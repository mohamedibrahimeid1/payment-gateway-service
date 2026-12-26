namespace PaymentGateway.Application.Contracts.Webhooks;

public sealed record ProviderWebhookPayload(
    string EventId,
    string EventType,
    Guid? PaymentId,
    string? ProviderTransactionId,
    string? Status,
    string? FailureReason);
