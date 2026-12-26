using MediatR;
using PaymentGateway.Application.Contracts.Payments;

namespace PaymentGateway.Application.Features.Payments.Commands.CapturePayment;

public sealed record CapturePaymentCommand(Guid PaymentId) : IRequest<PaymentDto>;
