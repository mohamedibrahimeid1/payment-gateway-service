using System.Text.Json;
using MassTransit;
using Microsoft.Extensions.Logging;
using PaymentGateway.Application.Contracts.Events;
using PaymentGateway.Infrastructure.Persistence;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Messaging.Consumers;

public sealed class PaymentCompletedConsumer : IConsumer<PaymentCompleted>
{
    private readonly PaymentDbContext _dbContext;
    private readonly ILogger<PaymentCompletedConsumer> _logger;

    public PaymentCompletedConsumer(PaymentDbContext dbContext, ILogger<PaymentCompletedConsumer> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<PaymentCompleted> context)
    {
        var message = context.Message;
        _logger.LogInformation(
            "Consumed PaymentCompleted for {PaymentId} ({MerchantReference})",
            message.PaymentId,
            message.MerchantReference);

        _dbContext.PaymentEventLogs.Add(new PaymentEventLog
        {
            Id = Guid.NewGuid(),
            PaymentId = message.PaymentId,
            EventType = nameof(PaymentCompleted),
            Payload = JsonSerializer.Serialize(message),
            ReceivedAt = DateTimeOffset.UtcNow
        });

        await _dbContext.SaveChangesAsync(context.CancellationToken);
    }
}
