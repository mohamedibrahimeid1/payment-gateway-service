using Microsoft.EntityFrameworkCore;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Persistence;

public sealed class IdempotencyStore : IIdempotencyStore
{
    private readonly PaymentDbContext _dbContext;

    public IdempotencyStore(PaymentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IdempotencyLookupResult> TryBeginAsync(
        string key,
        string requestHash,
        CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.IdempotencyRecords
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken);

        if (existing is not null)
        {
            return Evaluate(existing, requestHash);
        }

        _dbContext.IdempotencyRecords.Add(new IdempotencyRecord
        {
            Key = key,
            RequestHash = requestHash,
            Status = IdempotencyStatuses.InProgress,
            CreatedAt = DateTimeOffset.UtcNow
        });

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return new IdempotencyLookupResult(IdempotencyLookupStatus.Miss);
        }
        catch (DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            var raced = await _dbContext.IdempotencyRecords
                .AsNoTracking()
                .FirstAsync(x => x.Key == key, cancellationToken);
            return Evaluate(raced, requestHash);
        }
    }

    public async Task CompleteAsync(
        string key,
        int statusCode,
        string responseBody,
        CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.IdempotencyRecords.FirstOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (record is null)
        {
            return;
        }

        record.Status = IdempotencyStatuses.Completed;
        record.ResponseStatusCode = statusCode;
        record.ResponseBody = responseBody;
        record.CompletedAt = DateTimeOffset.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AbandonAsync(string key, CancellationToken cancellationToken = default)
    {
        var record = await _dbContext.IdempotencyRecords.FirstOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (record is null || record.Status == IdempotencyStatuses.Completed)
        {
            return;
        }

        _dbContext.IdempotencyRecords.Remove(record);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static IdempotencyLookupResult Evaluate(IdempotencyRecord existing, string requestHash)
    {
        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return new IdempotencyLookupResult(IdempotencyLookupStatus.Conflict);
        }

        if (existing.Status == IdempotencyStatuses.Completed)
        {
            return new IdempotencyLookupResult(
                IdempotencyLookupStatus.Replay,
                existing.ResponseStatusCode,
                existing.ResponseBody);
        }

        return new IdempotencyLookupResult(IdempotencyLookupStatus.InProgress);
    }
}
