namespace EventManagement.Domain.Events;

/// <summary>Lifecycle state of an event. Persisted as a string; never renumber or rename members without a migration.</summary>
public enum EventStatus
{
    Draft = 0,
    Published = 1,
    Cancelled = 2,
    Completed = 3,
}
