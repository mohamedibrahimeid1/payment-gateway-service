namespace PaymentGateway.Infrastructure.Persistence.Entities;

public sealed class ProcessedWebhookEvent
{
    public Guid Id { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; set; }
}
