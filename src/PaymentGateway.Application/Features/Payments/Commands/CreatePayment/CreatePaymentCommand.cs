using MediatR;
using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Application.Features.Payments.Commands.CreatePayment;

public sealed record CreatePaymentCommand(
    string MerchantReference,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    string PaymentToken,
    string CustomerEmail,
    bool CaptureImmediately,
    string? IdempotencyKey) : IRequest<PaymentDto>;
