using MediatR;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Application.Mapping;

namespace PaymentGateway.Application.Features.Payments.Queries.ListPayments;

public sealed class ListPaymentsQueryHandler : IRequestHandler<ListPaymentsQuery, PagedResult<PaymentDto>>
{
    private readonly IPaymentRepository _payments;

    public ListPaymentsQueryHandler(IPaymentRepository payments)
    {
        _payments = payments;
    }

    public async Task<PagedResult<PaymentDto>> Handle(ListPaymentsQuery request, CancellationToken cancellationToken)
    {
        var (items, total) = await _payments.ListAsync(
            request.Status,
            request.Method,
            request.Page,
            request.PageSize,
            cancellationToken);

        return new PagedResult<PaymentDto>(
            items.Select(PaymentMapper.ToDto).ToList(),
            request.Page,
            request.PageSize,
            total);
    }
}
