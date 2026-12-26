using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PaymentGateway.Infrastructure.Persistence.Entities;

namespace PaymentGateway.Infrastructure.Persistence.Configurations;

public sealed class PaymentEventLogConfiguration : IEntityTypeConfiguration<PaymentEventLog>
{
    public void Configure(EntityTypeBuilder<PaymentEventLog> builder)
    {
        builder.ToTable("payment_event_logs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.EventType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Payload).HasColumnType("text").IsRequired();
        builder.HasIndex(x => x.PaymentId);
    }
}
