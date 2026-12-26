using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Api.Contracts;

public sealed record CreatePaymentRequest(
    string MerchantReference,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    string PaymentToken,
    string CustomerEmail,
    bool CaptureImmediately = true);
