namespace PaymentGateway.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
