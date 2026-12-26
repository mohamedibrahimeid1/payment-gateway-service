namespace PaymentGateway.Domain.Enums;

public enum PaymentStatus
{
    Pending = 0,
    Authorized = 1,
    Captured = 2,
    Failed = 3,
    PartiallyRefunded = 4,
    Refunded = 5
}
