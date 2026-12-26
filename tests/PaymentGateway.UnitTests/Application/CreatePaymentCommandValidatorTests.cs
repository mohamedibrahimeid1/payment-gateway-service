using FluentAssertions;
using PaymentGateway.Application.Features.Payments.Commands.CreatePayment;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.UnitTests.Application;

public sealed class CreatePaymentCommandValidatorTests
{
    private readonly CreatePaymentCommandValidator _validator = new();

    [Fact]
    public void Valid_command_passes()
    {
        var result = _validator.Validate(Valid());
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Amount_must_be_positive(decimal amount)
    {
        var result = _validator.Validate(Valid() with { Amount = amount });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreatePaymentCommand.Amount));
    }

    [Fact]
    public void Currency_must_be_iso_code()
    {
        var result = _validator.Validate(Valid() with { Currency = "US" });
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Email_must_be_valid()
    {
        var result = _validator.Validate(Valid() with { CustomerEmail = "not-an-email" });
        result.IsValid.Should().BeFalse();
    }

    private static CreatePaymentCommand Valid() =>
        new("ORD-1", 10m, "USD", PaymentMethod.Card, "tok_visa", "buyer@example.com", true, null);
}
