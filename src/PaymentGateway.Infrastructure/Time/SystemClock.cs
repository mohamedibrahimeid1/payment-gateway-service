using PaymentGateway.Application.Abstractions;

namespace PaymentGateway.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
