using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Domain.Exceptions;

public sealed class InvalidPaymentStateException : DomainException
{
    public InvalidPaymentStateException(Guid paymentId, PaymentStatus current, string action)
        : base($"Cannot {action} payment '{paymentId}' while it is {current}.")
    {
        PaymentId = paymentId;
        CurrentStatus = current;
        Action = action;
    }

    public Guid PaymentId { get; }
    public PaymentStatus CurrentStatus { get; }
    public string Action { get; }
}
