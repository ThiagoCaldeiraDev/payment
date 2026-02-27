using Microsoft.EntityFrameworkCore;
using PaymentSystem.PaymentApi.Domain.Entities;

namespace PaymentSystem.PaymentApi.Infra.Data.Context;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("payments");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).ValueGeneratedNever();
            entity.Property(p => p.OrderId).IsRequired();
            entity.Property(p => p.CustomerId).IsRequired();
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.Method).HasConversion<string>().HasMaxLength(50);
            entity.Property(p => p.Status).HasConversion<string>().HasMaxLength(50);
            entity.Property(p => p.CorrelationId).HasMaxLength(100);
            entity.HasIndex(p => p.OrderId);
            entity.HasIndex(p => p.CustomerId);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("outbox_messages");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Id).ValueGeneratedNever();
            entity.Property(m => m.EventType).HasMaxLength(200).IsRequired();
            entity.Property(m => m.Payload).IsRequired();
            entity.Property(m => m.CorrelationId).HasMaxLength(100);
            entity.Property(m => m.Error).HasMaxLength(2000);
            entity.HasIndex(m => new { m.ProcessedAt, m.CreatedAt })
                  .HasDatabaseName("IX_outbox_messages_pending");
            entity.Ignore(m => m.IsProcessed);
        });

        base.OnModelCreating(modelBuilder);
    }
}
