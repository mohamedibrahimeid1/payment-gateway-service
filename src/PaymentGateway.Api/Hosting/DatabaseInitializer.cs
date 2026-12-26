using Microsoft.EntityFrameworkCore;
using PaymentGateway.Infrastructure.Persistence;

namespace PaymentGateway.Api.Hosting;

public static class DatabaseInitializer
{
    public static async Task MigrateAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        await db.Database.MigrateAsync();
    }
}
