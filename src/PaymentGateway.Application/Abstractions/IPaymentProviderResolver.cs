using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Abstractions;

public interface IPaymentProviderResolver
{
    IPaymentProvider Resolve(PaymentMethod method);

    IPaymentProvider ResolveByName(string providerName);
}
