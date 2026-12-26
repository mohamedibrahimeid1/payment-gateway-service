namespace PaymentGateway.Infrastructure.Persistence.Entities;

public sealed class PaymentEventLog
{
    public Guid Id { get; set; }
    public Guid PaymentId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public DateTimeOffset ReceivedAt { get; set; }
}
