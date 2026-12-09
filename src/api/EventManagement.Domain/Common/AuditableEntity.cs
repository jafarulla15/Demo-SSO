namespace EventManagement.Domain.Common;

/// <summary>
/// Base type for aggregate roots that are audited and soft-deleted.
/// Audit columns are populated by the persistence layer (AuditingInterceptor), never by callers.
/// </summary>
public abstract class AuditableEntity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAt { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    /// <summary>SQL Server rowversion used for optimistic concurrency.</summary>
    public byte[] RowVersion { get; set; } = [];
}
