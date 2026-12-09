using EventManagement.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace EventManagement.Application.Abstractions;

/// <summary>
/// The persistence contract the Application layer depends on. Implemented by AppDbContext in Infrastructure.
/// Deliberately thin: no generic repository on top of EF Core (see docs/EF_CORE_STANDARDS.md).
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Event> Events { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
