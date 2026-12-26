using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Infrastructure.Persistence;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Messaging.Consumers;

public sealed class PaymentRefundedConsumer : IConsumer<PaymentRefunded>
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<PaymentRefundedConsumer> _logger;

    public PaymentRefundedConsumer(PaymentDbContext dbContext, ILogger<PaymentRefundedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentRefunded> context)
    {
        var message = context.Message;
        _logger.LogInformation(
            "Consumed PaymentRefunded for {PaymentId}, amount {Amount}",
            message.PaymentId,
            message.RefundAmount);

        _dbContext.PaymentEventLogs.Add(new PaymentEventLog
        {
            Id = Guid.NewGuid(),
            PaymentId = message.PaymentId,
            EventType = nameof(PaymentRefunded),
            Payload = JsonSerializer.Serialize(message),
            ReceivedAt = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(context.CancellationToken);
    }
}
