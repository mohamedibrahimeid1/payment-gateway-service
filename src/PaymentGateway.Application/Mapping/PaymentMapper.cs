using PaymentGateway.Application.Contracts.Payments;
using PaymentGateway.Domain.Entities;

namespace PaymentGateway.Application.Mapping;

internal static class PaymentMapper
{
    public static PaymentDto ToDto(Payment payment) =>
        new(
            payment.Id,
            payment.MerchantReference,
            payment.Amount,
            payment.CapturedAmount,
            payment.RefundedAmount,
            payment.Currency,
            payment.Method,
            payment.Status,
            payment.ProviderName,
            payment.ProviderTransactionId,
            payment.FailureReason,
            payment.CustomerEmail,
            payment.CreatedAt,
            payment.UpdatedAt,
            payment.Refunds
                .OrderBy(r => r.CreatedAt)
                .Select(r => new RefundDto(r.Id, r.Amount, r.Currency, r.ProviderRefundId, r.CreatedAt))
                .ToList());
}
