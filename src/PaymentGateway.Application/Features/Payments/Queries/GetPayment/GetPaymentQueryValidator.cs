using FluentValidation;

namespace PaymentGateway.Application.Features.Payments.Queries.GetPayment;

public sealed class GetPaymentQueryValidator : AbstractValidator<GetPaymentQuery>
{
    public GetPaymentQueryValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
    }
}
