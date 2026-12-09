using EventManagement.Application.Common.Grid;
using EventManagement.Application.Events;
using EventManagement.Domain.Events;

namespace EventManagement.Application.Tests.Validation;

public sealed class ValidatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 5, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GridRequest_BlockLargerThanMax_IsInvalid()
    {
        var result = new GridRequestValidator().Validate(new GridRequest { StartRow = 0, EndRow = GridRequestValidator.MaxBlockSize + 1 });

        Assert.False(result.IsValid);
    }

    [Fact]
    public void GridRequest_DefaultBlock_IsValid()
    {
        Assert.True(new GridRequestValidator().Validate(new GridRequest()).IsValid);
    }

    [Fact]
    public void CreateEvent_EndBeforeStart_IsInvalid()
    {
        var result = new CreateEventRequestValidator().Validate(ValidCreate() with { EndsAt = Start.AddHours(-1) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateEventRequest.EndsAt));
    }

    [Fact]
    public void CreateEvent_TitleTooLong_IsInvalid()
    {
        var result = new CreateEventRequestValidator().Validate(ValidCreate() with { Title = new string('x', Event.TitleMaxLength + 1) });

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateEventRequest.Title));
    }

    [Fact]
    public void UpdateEvent_WithoutRowVersion_IsInvalid()
    {
        var request = new UpdateEventRequest
        {
            Title = "T", Category = "C", Venue = "V", StartsAt = Start, EndsAt = Start.AddHours(1), RowVersion = [],
        };

        var result = new UpdateEventRequestValidator().Validate(request);

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateEventRequest.RowVersion));
    }

    [Fact]
    public void CreateEvent_Valid_Passes()
    {
        Assert.True(new CreateEventRequestValidator().Validate(ValidCreate()).IsValid);
    }

    private static CreateEventRequest ValidCreate() => new()
    {
        Title = "Angular Summit",
        Category = "Conference",
        Venue = "Main Hall",
        StartsAt = Start,
        EndsAt = Start.AddHours(8),
        Capacity = 100,
        TicketPrice = 49.99m,
        Status = EventStatus.Published,
    };
}
