using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Features.Payments.Commands.RefundPayment;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.UnitTests.Application;

public sealed class RefundPaymentCommandHandlerTests
{
    [Fact]
    public async Task Partial_refund_publishes_refunded_event()
    {
        var payment = CapturedPayment();
        var payments = Substitute.For<IPaymentRepository>();
        payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var provider = Substitute.For<IPaymentProvider>();
        provider.Name.Returns("FakeCard");
        provider.RefundAsync(Arg.Any<ProviderRefundRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderRefundResult(true, "rfnd_1", null));

        var resolver = Substitute.For<IPaymentProviderResolver>();
        resolver.ResolveByName("FakeCard").Returns(provider);

        var events = Substitute.For<IIntegrationEventPublisher>();
        var clock = Substitute.For<IClock>();
        clock.UtcNow.Returns(payment.CreatedAt.AddMinutes(5));

        var handler = new RefundPaymentCommandHandler(
            payments,
            resolver,
            Substitute.For<IUnitOfWork>(),
            events,
            clock,
            NullLogger<RefundPaymentCommandHandler>.Instance);

        var result = await handler.Handle(new RefundPaymentCommand(payment.Id, 4m), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.PartiallyRefunded);
        result.RefundedAmount.Should().Be(4m);
        await events.Received(1).PublishAsync(Arg.Is<PaymentRefunded>(e => e.RefundAmount == 4m && !e.FullyRefunded), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refund_of_authorized_payment_is_rejected()
    {
        var payment = Payment.Create("ORD-2", 20m, "USD", PaymentMethod.Wallet, "FakeWallet", "buyer@example.com", "wallet_ok", DateTimeOffset.UtcNow);
        payment.MarkAuthorized("wallet_1", DateTimeOffset.UtcNow);

        var payments = Substitute.For<IPaymentRepository>();
        payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var handler = new RefundPaymentCommandHandler(
            payments,
            Substitute.For<IPaymentProviderResolver>(),
            Substitute.For<IUnitOfWork>(),
            Substitute.For<IIntegrationEventPublisher>(),
            Substitute.For<IClock>(),
            NullLogger<RefundPaymentCommandHandler>.Instance);

        var act = () => handler.Handle(new RefundPaymentCommand(payment.Id, null), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidPaymentStateException>();
    }

    private static Payment CapturedPayment()
    {
        var payment = Payment.Create("ORD-2", 20m, "USD", PaymentMethod.Card, "FakeCard", "buyer@example.com", "tok_visa", DateTimeOffset.UtcNow);
        payment.MarkAuthorized("card_1", DateTimeOffset.UtcNow);
        payment.MarkCaptured(DateTimeOffset.UtcNow);
        return payment;
    }
}
