using EventManagement.Domain.Common;
using EventManagement.Domain.Events;

namespace EventManagement.Application.Tests.Domain;

public sealed class EventTests
{
    private static readonly DateTimeOffset Start = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_WithEndBeforeStart_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Event.Create("Title", null, "Cat", "Venue", Start, Start.AddMinutes(-1), 10, 0, EventStatus.Draft));
    }

    [Fact]
    public void Create_WithNegativePrice_Throws()
    {
        Assert.Throws<DomainException>(() =>
            Event.Create("Title", null, "Cat", "Venue", Start, Start.AddHours(1), 10, -1, EventStatus.Draft));
    }

    [Fact]
    public void Create_TrimsTextAndNormalisesEmptyDescription()
    {
        var e = Event.Create("  Title  ", "   ", " Cat ", " Venue ", Start, Start.AddHours(1), 10, 5, EventStatus.Draft);

        Assert.Equal("Title", e.Title);
        Assert.Null(e.Description);
        Assert.Equal("Cat", e.Category);
        Assert.Equal("Venue", e.Venue);
    }

    [Fact]
    public void Create_AssignsTimeOrderedId()
    {
        var a = Event.Create("A", null, "C", "V", Start, Start.AddHours(1), 1, 0, EventStatus.Draft);
        var b = Event.Create("B", null, "C", "V", Start, Start.AddHours(1), 1, 0, EventStatus.Draft);

        Assert.NotEqual(Guid.Empty, a.Id);
        Assert.NotEqual(a.Id, b.Id);
    }
}
