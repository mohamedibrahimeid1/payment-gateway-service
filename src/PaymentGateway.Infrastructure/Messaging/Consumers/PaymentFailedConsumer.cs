using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Infrastructure.Persistence;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Messaging.Consumers;

public sealed class PaymentFailedConsumer : IConsumer<PaymentFailed>
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<PaymentFailedConsumer> _logger;

    public PaymentFailedConsumer(PaymentDbContext dbContext, ILogger<PaymentFailedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentFailed> context)
    {
        var message = context.Message;
        _logger.LogInformation("Consumed PaymentFailed for {PaymentId}: {Reason}", message.PaymentId, message.Reason);

        _dbContext.PaymentEventLogs.Add(new PaymentEventLog
        {
            Id = Guid.NewGuid(),
            PaymentId = message.PaymentId,
            EventType = nameof(PaymentFailed),
            Payload = JsonSerializer.Serialize(message),
            ReceivedAt = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(context.CancellationToken);
    }
}
