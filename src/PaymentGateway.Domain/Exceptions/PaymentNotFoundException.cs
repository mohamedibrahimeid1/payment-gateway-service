namespace PaymentGateway.Domain.Exceptions;

public sealed class PaymentNotFoundException : DomainException
{
    public PaymentNotFoundException(Guid paymentId)
        : base($"Payment '{paymentId}' was not found.")
    {
        PaymentId = paymentId;
    }

    public Guid PaymentId { get; }
}
