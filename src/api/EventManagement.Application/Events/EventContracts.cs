using EventManagement.Domain.Events;

namespace EventManagement.Application.Events;

/// <summary>Row shape for the list grid. Excludes large fields (description) to keep blocks small.</summary>
public sealed record EventListItemDto(
    Guid Id,
    string Title,
    string Category,
    string Venue,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Capacity,
    decimal TicketPrice,
    EventStatus Status,
    DateTimeOffset? UpdatedAt,
    string? UpdatedBy);

/// <summary>Full event detail, returned by GET/POST/PUT.</summary>
public sealed record EventDto(
    Guid Id,
    string Title,
    string? Description,
    string Category,
    string Venue,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    int Capacity,
    decimal TicketPrice,
    EventStatus Status,
    DateTimeOffset CreatedAt,
    string CreatedBy,
    DateTimeOffset? UpdatedAt,
    string? UpdatedBy,
    byte[] RowVersion);

/// <summary>Body of <c>POST /api/v1/events</c>.</summary>
public record CreateEventRequest
{
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Venue { get; init; } = string.Empty;
    public DateTimeOffset StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public int Capacity { get; init; }
    public decimal TicketPrice { get; init; }
    public EventStatus Status { get; init; } = EventStatus.Draft;
}

/// <summary>Body of <c>PUT /api/v1/events/{id}</c>. <see cref="RowVersion"/> is the value last read by the client.</summary>
public sealed record UpdateEventRequest : CreateEventRequest
{
    public byte[] RowVersion { get; init; } = [];
}
