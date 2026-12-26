using PaymentGateway.Domain.Enums;
using PaymentGateway.Domain.Exceptions;

namespace PaymentGateway.Domain.Entities;

public sealed class Payment
{
    private readonly List<PaymentRefund> _refunds = [];

    private Payment()
    {
        MerchantReference = string.Empty;
        Currency = string.Empty;
        ProviderName = string.Empty;
        CustomerEmail = string.Empty;
        PaymentToken = string.Empty;
    }

    private Payment(
        Guid id,
        string merchantReference,
        decimal amount,
        string currency,
        PaymentMethod method,
        string providerName,
        string customerEmail,
        string paymentToken,
        DateTimeOffset createdAt)
    {
        Id = id;
        MerchantReference = merchantReference;
        Amount = amount;
        Currency = currency;
        Method = method;
        ProviderName = providerName;
        CustomerEmail = customerEmail;
        PaymentToken = paymentToken;
        Status = PaymentStatus.Pending;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string MerchantReference { get; private set; }
    public decimal Amount { get; private set; }
    public decimal CapturedAmount { get; private set; }
    public decimal RefundedAmount { get; private set; }
    public string Currency { get; private set; }
    public PaymentMethod Method { get; private set; }
    public PaymentStatus Status { get; private set; }
    public string ProviderName { get; private set; }
    public string? ProviderTransactionId { get; private set; }
    public string? FailureReason { get; private set; }
    public string CustomerEmail { get; private set; }
    public string PaymentToken { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyCollection<PaymentRefund> Refunds => _refunds;

    public decimal RemainingRefundableAmount => CapturedAmount - RefundedAmount;

    public static Payment Create(
        string merchantReference,
        decimal amount,
        string currency,
        PaymentMethod method,
        string providerName,
        string customerEmail,
        string paymentToken,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(merchantReference))
        {
            throw new DomainException("Merchant reference is required.");
        }

        if (amount <= 0)
        {
            throw new DomainException("Amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
        {
            throw new DomainException("Currency must be a 3-letter ISO code.");
        }

        if (string.IsNullOrWhiteSpace(providerName))
        {
            throw new DomainException("Provider name is required.");
        }

        if (string.IsNullOrWhiteSpace(customerEmail))
        {
            throw new DomainException("Customer email is required.");
        }

        if (string.IsNullOrWhiteSpace(paymentToken))
        {
            throw new DomainException("Payment token is required.");
        }

        return new Payment(
            Guid.NewGuid(),
            merchantReference.Trim(),
            decimal.Round(amount, 2, MidpointRounding.AwayFromZero),
            currency.Trim().ToUpperInvariant(),
            method,
            providerName,
            customerEmail.Trim(),
            paymentToken.Trim(),
            createdAt);
    }

    public void MarkAuthorized(string providerTransactionId, DateTimeOffset occurredAt)
    {
        EnsureStatus(PaymentStatus.Pending, "authorize");
        ArgumentException.ThrowIfNullOrWhiteSpace(providerTransactionId);

        ProviderTransactionId = providerTransactionId;
        Status = PaymentStatus.Authorized;
        FailureReason = null;
        Touch(occurredAt);
    }

    public void MarkCaptured(DateTimeOffset occurredAt)
    {
        EnsureStatus(PaymentStatus.Authorized, "capture");

        CapturedAmount = Amount;
        Status = PaymentStatus.Captured;
        Touch(occurredAt);
    }

    public void MarkFailed(string reason, DateTimeOffset occurredAt)
    {
        if (Status is PaymentStatus.Captured or PaymentStatus.Refunded or PaymentStatus.PartiallyRefunded)
        {
            throw new InvalidPaymentStateException(Id, Status, "fail");
        }

        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Payment failed." : reason.Trim();
        Status = PaymentStatus.Failed;
        Touch(occurredAt);
    }

    public PaymentRefund ApplyRefund(decimal amount, string providerRefundId, DateTimeOffset occurredAt)
    {
        if (Status is not (PaymentStatus.Captured or PaymentStatus.PartiallyRefunded))
        {
            throw new InvalidPaymentStateException(Id, Status, "refund");
        }

        var rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded <= 0)
        {
            throw new DomainException("Refund amount must be greater than zero.");
        }

        if (rounded > RemainingRefundableAmount)
        {
            throw new DomainException(
                $"Refund amount {rounded} exceeds remaining refundable amount {RemainingRefundableAmount}.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(providerRefundId);

        var refund = new PaymentRefund(Id, rounded, Currency, providerRefundId, occurredAt);
        _refunds.Add(refund);
        RefundedAmount += rounded;
        Status = RefundedAmount == CapturedAmount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
        Touch(occurredAt);
        return refund;
    }

    public void ApplyProviderCapture(string providerTransactionId, DateTimeOffset occurredAt)
    {
        if (Status == PaymentStatus.Captured)
        {
            return;
        }

        if (Status == PaymentStatus.Pending)
        {
            MarkAuthorized(providerTransactionId, occurredAt);
        }

        if (Status == PaymentStatus.Authorized)
        {
            MarkCaptured(occurredAt);
            return;
        }

        throw new InvalidPaymentStateException(Id, Status, "apply provider capture");
    }

    private void EnsureStatus(PaymentStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidPaymentStateException(Id, Status, action);
        }
    }

    private void Touch(DateTimeOffset occurredAt) => UpdatedAt = occurredAt;
}
