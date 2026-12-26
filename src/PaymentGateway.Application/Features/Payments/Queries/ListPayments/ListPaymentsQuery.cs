using MediatR;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Features.Payments.Queries.ListPayments;

public sealed record ListPaymentsQuery(
    PaymentStatus? Status,
    PaymentMethod? Method,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<PaymentDto>>;
