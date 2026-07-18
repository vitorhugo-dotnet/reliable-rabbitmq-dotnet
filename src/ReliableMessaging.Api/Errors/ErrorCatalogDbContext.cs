using Microsoft.EntityFrameworkCore;

namespace ReliableMessaging.Api.Errors;

public sealed class ErrorCatalogDbContext(DbContextOptions<ErrorCatalogDbContext> options)
    : DbContext(options)
{
    public DbSet<ErrorRecord> ErrorRecords => Set<ErrorRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ErrorRecord>();
        entity.ToTable("notification_errors");
        entity.HasKey(x => x.OriginalMessageId);
        entity.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
        entity.Property(x => x.ExceptionType).HasMaxLength(500).IsRequired();
        entity.Property(x => x.ExceptionMessage).HasMaxLength(4000).IsRequired();
        entity.Property(x => x.Version).IsConcurrencyToken();
        entity.HasIndex(x => x.FailedAtUtc);
        entity.HasIndex(x => x.CorrelationId);
    }
}
