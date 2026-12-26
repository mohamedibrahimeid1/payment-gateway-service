namespace PaymentGateway.Application.Abstractions;

public interface IWebhookEventStore
{
    Task<bool> TryRecordAsync(
        string providerName,
        string eventId,
        string eventType,
        CancellationToken cancellationToken = default);
}
