using Microsoft.EntityFrameworkCore;
using PaymentGateway.Application.Abstractions;
using PaymentGateway.Domain.Entities;
using PaymentGateway.Domain.Enums;

namespace PaymentGateway.Infrastructure.Persistence;

public sealed class PaymentRepository : IPaymentRepository
{
    private readonly PaymentDbContext _dbContext;

    public PaymentRepository(PaymentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        await _dbContext.Payments.AddAsync(payment, cancellationToken);
    }

    public void AddRefund(PaymentRefund refund)
    {
        _dbContext.PaymentRefunds.Add(refund);
    }

    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Payments
            .Include(x => x.Refunds)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Payment?> GetByProviderTransactionIdAsync(
        string providerTransactionId,
        CancellationToken cancellationToken = default) =>
        _dbContext.Payments
            .Include(x => x.Refunds)
            .FirstOrDefaultAsync(x => x.ProviderTransactionId == providerTransactionId, cancellationToken);

    public async Task<(IReadOnlyList<Payment> Items, int TotalCount)> ListAsync(
        PaymentStatus? status,
        PaymentMethod? method,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Payments.AsNoTracking().Include(x => x.Refunds).AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(x => x.Status == status.Value);
        }

        if (method.HasValue)
        {
            query = query.Where(x => x.Method == method.Value);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }
}
