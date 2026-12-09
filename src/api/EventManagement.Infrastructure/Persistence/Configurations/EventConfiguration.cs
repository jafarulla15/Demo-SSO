using EventManagement.Domain.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventManagement.Infrastructure.Persistence.Configurations;

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable("Events", t =>
        {
            t.HasCheckConstraint("CK_Events_EndsAfterStart", "[EndsAt] > [StartsAt]");
            t.HasCheckConstraint("CK_Events_Capacity", "[Capacity] >= 0");
            t.HasCheckConstraint("CK_Events_TicketPrice", "[TicketPrice] >= 0");
        });

        builder.ConfigureAuditable();

        builder.Property(e => e.Title).HasMaxLength(Event.TitleMaxLength).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(Event.DescriptionMaxLength);
        builder.Property(e => e.Category).HasMaxLength(Event.CategoryMaxLength).IsRequired();
        builder.Property(e => e.Venue).HasMaxLength(Event.VenueMaxLength).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        // Indexes support the grid's default sort and the most common filters.
        // Filtered on IsDeleted so soft-deleted rows don't bloat them.
        builder.HasIndex(e => e.StartsAt).HasFilter("[IsDeleted] = 0");
        builder.HasIndex(e => e.Status).HasFilter("[IsDeleted] = 0");
        builder.HasIndex(e => e.Category).HasFilter("[IsDeleted] = 0");
        builder.HasIndex(e => e.Title).HasFilter("[IsDeleted] = 0");
    }
}
