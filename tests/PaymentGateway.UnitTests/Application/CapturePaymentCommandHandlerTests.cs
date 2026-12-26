using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Application.Features.Payments.Commands.CapturePayment;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.UnitTests.Application;

public sealed class CapturePaymentCommandHandlerTests
{
    [Fact]
    public async Task Capture_is_idempotent_when_already_captured()
    {
        var payment = Payment.Create("ORD-3", 15m, "EUR", PaymentMethod.Card, "FakeCard", "buyer@example.com", "tok_visa", DateTimeOffset.UtcNow);
        payment.MarkAuthorized("card_9", DateTimeOffset.UtcNow);
        payment.MarkCaptured(DateTimeOffset.UtcNow);

        var payments = Substitute.For<IPaymentRepository>();
        payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);
        var provider = Substitute.For<IPaymentProvider>();
        var resolver = Substitute.For<IPaymentProviderResolver>();

        var handler = new CapturePaymentCommandHandler(
            payments,
            resolver,
            Substitute.For<IUnitOfWork>(),
            Substitute.For<IIntegrationEventPublisher>(),
            Substitute.For<IClock>(),
            NullLogger<CapturePaymentCommandHandler>.Instance);

        var result = await handler.Handle(new CapturePaymentCommand(payment.Id), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.Captured);
        await provider.DidNotReceive().CaptureAsync(Arg.Any<ProviderCaptureRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Successful_capture_publishes_completed()
    {
        var payment = Payment.Create("ORD-3", 15m, "EUR", PaymentMethod.Card, "FakeCard", "buyer@example.com", "tok_visa", DateTimeOffset.UtcNow);
        payment.MarkAuthorized("card_9", DateTimeOffset.UtcNow);

        var payments = Substitute.For<IPaymentRepository>();
        payments.GetByIdAsync(payment.Id, Arg.Any<CancellationToken>()).Returns(payment);

        var provider = Substitute.For<IPaymentProvider>();
        provider.CaptureAsync(Arg.Any<ProviderCaptureRequest>(), Arg.Any<CancellationToken>())
            .Returns(new ProviderCaptureResult(true, null));

        var resolver = Substitute.For<IPaymentProviderResolver>();
        resolver.ResolveByName("FakeCard").Returns(provider);

        var events = Substitute.For<IIntegrationEventPublisher>();
        var clock = Substitute.For<IClock>();
        clock.UtcNow.Returns(DateTimeOffset.UtcNow);

        var handler = new CapturePaymentCommandHandler(
            payments,
            resolver,
            Substitute.For<IUnitOfWork>(),
            events,
            clock,
            NullLogger<CapturePaymentCommandHandler>.Instance);

        var result = await handler.Handle(new CapturePaymentCommand(payment.Id), CancellationToken.None);

        result.Status.Should().Be(PaymentStatus.Captured);
        await events.Received(1).PublishAsync(Arg.Any<PaymentCompleted>(), Arg.Any<CancellationToken>());
    }
}
