using EventManagement.Domain.Common;

namespace EventManagement.Domain.Events;

/// <summary>An organised event (conference, workshop, meetup, ...).</summary>
public sealed class Event : AuditableEntity
{
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int CategoryMaxLength = 100;
    public const int VenueMaxLength = 300;
    public const int MaxCapacity = 1_000_000;

    // Required by EF Core for materialisation.
    private Event() { }

    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public string Venue { get; private set; } = string.Empty;
    public DateTimeOffset StartsAt { get; private set; }
    public DateTimeOffset EndsAt { get; private set; }
    public int Capacity { get; private set; }
    public decimal TicketPrice { get; private set; }
    public EventStatus Status { get; private set; }

    public static Event Create(
        string title,
        string? description,
        string category,
        string venue,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        int capacity,
        decimal ticketPrice,
        EventStatus status)
    {
        var entity = new Event();
        entity.Apply(title, description, category, venue, startsAt, endsAt, capacity, ticketPrice, status);
        return entity;
    }

    public void Update(
        string title,
        string? description,
        string category,
        string venue,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        int capacity,
        decimal ticketPrice,
        EventStatus status)
    {
        Apply(title, description, category, venue, startsAt, endsAt, capacity, ticketPrice, status);
    }

    private void Apply(
        string title,
        string? description,
        string category,
        string venue,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        int capacity,
        decimal ticketPrice,
        EventStatus status)
    {
        // Invariants are enforced here even though the Application layer also validates input:
        // the domain must never be able to enter an invalid state, whoever calls it.
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Title is required.");
        }

        if (endsAt <= startsAt)
        {
            throw new DomainException("The event must end after it starts.");
        }

        if (capacity is < 0 or > MaxCapacity)
        {
            throw new DomainException($"Capacity must be between 0 and {MaxCapacity}.");
        }

        if (ticketPrice < 0)
        {
            throw new DomainException("Ticket price cannot be negative.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainException("Unknown event status.");
        }

        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Category = category.Trim();
        Venue = venue.Trim();
        StartsAt = startsAt;
        EndsAt = endsAt;
        Capacity = capacity;
        TicketPrice = ticketPrice;
        Status = status;
    }
}
