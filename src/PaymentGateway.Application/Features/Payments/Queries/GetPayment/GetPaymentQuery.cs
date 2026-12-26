using MediatR;
using PaymentGateway.Application.Contracts.Payments;

namespace PaymentGateway.Application.Features.Payments.Queries.GetPayment;

public sealed record GetPaymentQuery(Guid PaymentId) : IRequest<PaymentDto>;
