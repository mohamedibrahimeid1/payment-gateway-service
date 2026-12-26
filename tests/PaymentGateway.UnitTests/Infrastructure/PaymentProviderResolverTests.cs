using FluentAssertions;
using NSubstitute;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;
using PaymentGateway.Infrastructure.Providers;

namespace PaymentGateway.UnitTests.Infrastructure;

public sealed class PaymentProviderResolverTests
{
    [Fact]
    public void Resolves_card_and_wallet_strategies()
    {
        var card = Substitute.For<IPaymentProvider>();
        card.Name.Returns("FakeCard");
        card.SupportedMethod.Returns(PaymentMethod.Card);

        var wallet = Substitute.For<IPaymentProvider>();
        wallet.Name.Returns("FakeWallet");
        wallet.SupportedMethod.Returns(PaymentMethod.Wallet);

        var resolver = new PaymentProviderResolver([card, wallet]);

        resolver.Resolve(PaymentMethod.Card).Should().BeSameAs(card);
        resolver.Resolve(PaymentMethod.Wallet).Should().BeSameAs(wallet);
        resolver.ResolveByName("fakewallet").Should().BeSameAs(wallet);
    }

    [Fact]
    public void Unknown_provider_name_throws()
    {
        var resolver = new PaymentProviderResolver([]);
        var act = () => resolver.ResolveByName("stripe");
        act.Should().Throw<DomainException>();
    }
}
