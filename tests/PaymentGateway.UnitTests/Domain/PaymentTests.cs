using FluentAssertions;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.UnitTests.Domain;

public sealed class PaymentTests
{
    private static readonly DateTimeOffset Now = new(2026, 4, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_sets_pending_status_and_normalizes_currency()
    {
        var payment = CreatePayment();

        payment.Status.Should().Be(PaymentStatus.Pending);
        payment.Currency.Should().Be("USD");
        payment.Amount.Should().Be(42.50m);
        payment.CapturedAmount.Should().Be(0);
    }

    [Fact]
    public void Capture_requires_authorization()
    {
        var payment = CreatePayment();

        var act = () => payment.MarkCaptured(Now);

        act.Should().Throw<InvalidPaymentStateException>();
    }

    [Fact]
    public void Full_refund_marks_payment_refunded()
    {
        var payment = CreateAuthorizedCaptured();

        payment.ApplyRefund(42.50m, "rfnd_1", Now.AddMinutes(2));

        payment.Status.Should().Be(PaymentStatus.Refunded);
        payment.RefundedAmount.Should().Be(42.50m);
        payment.RemainingRefundableAmount.Should().Be(0);
    }

    [Fact]
    public void Partial_refund_then_remainder_completes_refund()
    {
        var payment = CreateAuthorizedCaptured();

        payment.ApplyRefund(10m, "rfnd_1", Now.AddMinutes(2));
        payment.Status.Should().Be(PaymentStatus.PartiallyRefunded);

        payment.ApplyRefund(32.50m, "rfnd_2", Now.AddMinutes(3));
        payment.Status.Should().Be(PaymentStatus.Refunded);
        payment.Refunds.Should().HaveCount(2);
    }

    [Fact]
    public void Refund_cannot_exceed_captured_amount()
    {
        var payment = CreateAuthorizedCaptured();

        var act = () => payment.ApplyRefund(50m, "rfnd_1", Now);

        act.Should().Throw<DomainException>().WithMessage("*exceeds*");
    }

    [Fact]
    public void Failed_payment_cannot_be_captured()
    {
        var payment = CreatePayment();
        payment.MarkFailed("declined", Now);

        var act = () => payment.MarkCaptured(Now);

        act.Should().Throw<InvalidPaymentStateException>();
    }

    private static Payment CreatePayment() =>
        Payment.Create("ORD-100", 42.50m, "usd", PaymentMethod.Card, "FakeCard", "buyer@example.com", "tok_visa", Now);

    private static Payment CreateAuthorizedCaptured()
    {
        var payment = CreatePayment();
        payment.MarkAuthorized("card_abc", Now.AddSeconds(1));
        payment.MarkCaptured(Now.AddSeconds(2));
        return payment;
    }
}
