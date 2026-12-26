using Microsoft.EntityFrameworkCore;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Persistence;

public sealed class WebhookEventStore : IWebhookEventStore
{
    private readonly PaymentDbContext _dbContext;

    public WebhookEventStore(PaymentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<bool> TryRecordAsync(
        string providerName,
        string eventId,
        string eventType,
        CancellationToken cancellationToken = default)
    {
        var exists = await _dbContext.ProcessedWebhookEvents.AnyAsync(
            x => x.ProviderName == providerName && x.EventId == eventId,
            cancellationToken);

        if (exists)
        {
            return false;
        }

        _dbContext.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent
        {
            Id = Guid.NewGuid(),
            ProviderName = providerName,
            EventId = eventId,
            EventType = eventType,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            return false;
        }
    }
}
