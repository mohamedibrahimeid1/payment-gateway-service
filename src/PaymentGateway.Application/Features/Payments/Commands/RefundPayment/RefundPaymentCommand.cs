using MediatR;
using PaymentGateway.Application.Contracts.Payments;

namespace PaymentGateway.Application.Features.Payments.Commands.RefundPayment;

public sealed record RefundPaymentCommand(Guid PaymentId, decimal? Amount) : IRequest<PaymentDto>;
