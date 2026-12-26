namespace PaymentGateway.Domain.Entities;

public sealed class PaymentRefund
{
    private PaymentRefund()
    {
        ProviderRefundId = string.Empty;
        Currency = string.Empty;
    }

    internal PaymentRefund(Guid paymentId, decimal amount, string currency, string providerRefundId, DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        PaymentId = paymentId;
        Amount = amount;
        Currency = currency;
        ProviderRefundId = providerRefundId;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; }
    public string ProviderRefundId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}
