using PaymentGateway.Application.Abstractions;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Infrastructure.Providers;

public sealed class PaymentProviderResolver : IPaymentProviderResolver
{
    private readonly IReadOnlyDictionary<PaymentMethod, IPaymentProvider> _byMethod;
    private readonly IReadOnlyDictionary<string, IPaymentProvider> _byName;

    public PaymentProviderResolver(IEnumerable<IPaymentProvider> providers)
    {
        var list = providers.ToList();
        _byMethod = list.ToDictionary(p => p.SupportedMethod);
        _byName = list.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
    }

    public IPaymentProvider Resolve(PaymentMethod method) =>
        _byMethod.TryGetValue(method, out var provider)
            ? provider
            : throw new UnsupportedPaymentMethodException(method);

    public IPaymentProvider ResolveByName(string providerName) =>
        _byName.TryGetValue(providerName, out var provider)
            ? provider
            : throw new DomainException($"No payment provider is registered with name '{providerName}'.");
}
