using EventManagement.Application.Abstractions;
using EventManagement.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IApplicationDbContext
{
    public DbSet<Event> Events => Set<Event>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Every entity is configured in its own IEntityTypeConfiguration<T> class in ./Configurations.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Safe defaults: no unbounded nvarchar(max) unless a configuration opts in explicitly.
        configurationBuilder.Properties<string>().HaveMaxLength(256);
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }
}
