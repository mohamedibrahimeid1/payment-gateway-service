using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Domain.Exceptions;

public sealed class UnsupportedPaymentMethodException : DomainException
{
    public UnsupportedPaymentMethodException(PaymentMethod method)
        : base($"No payment provider is registered for method '{method}'.")
    {
        Method = method;
    }

    public PaymentMethod Method { get; }
}
