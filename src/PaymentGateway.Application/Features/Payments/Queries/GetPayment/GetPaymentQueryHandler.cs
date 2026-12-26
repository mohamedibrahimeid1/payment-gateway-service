using MediatR;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Mapping;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Application.Features.Payments.Queries.GetPayment;

public sealed class GetPaymentQueryHandler : IRequestHandler<GetPaymentQuery, PaymentDto>
{
    private readonly IPaymentRepository _payments;

    public GetPaymentQueryHandler(IPaymentRepository payments)
    {
        _payments = payments;
    }

    public async Task<PaymentDto> Handle(GetPaymentQuery request, CancellationToken cancellationToken)
    {
        var payment = await _payments.GetByIdAsync(request.PaymentId, cancellationToken)
                      ?? throw new PaymentNotFoundException(request.PaymentId);

        return PaymentMapper.ToDto(payment);
    }
}
