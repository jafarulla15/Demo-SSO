using EventManagement.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

/// <summary>Shared mapping for audit, soft-delete and concurrency columns.</summary>
internal static class AuditableEntityConfiguration
{
    public static void ConfigureAuditable<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : AuditableEntity
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.CreatedBy).HasMaxLength(256).IsRequired();
        builder.Property(e => e.UpdatedBy).HasMaxLength(256);
        builder.Property(e => e.DeletedBy).HasMaxLength(256);

        builder.Property(e => e.RowVersion).IsRowVersion();

        // Soft-deleted rows are invisible to every query unless IgnoreQueryFilters() is used deliberately.
        builder.HasQueryFilter(e => !e.IsDeleted);
    }
}
