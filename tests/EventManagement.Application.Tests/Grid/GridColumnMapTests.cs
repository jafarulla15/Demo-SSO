using System.Text.Json;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Grid;
using EventManagement.Application.Events;
using EventManagement.Domain.Events;

namespace EventManagement.Application.Tests.Grid;

/// <summary>
/// Exercises the real Events column whitelist against LINQ-to-Objects. The same expression trees are
/// translated to SQL by EF Core; SQL-specific behaviour (collation) is covered by integration tests.
/// </summary>
public sealed class GridColumnMapTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly IQueryable<Event> Data = new[]
    {
        Make("Angular Summit", "Conference", Day1, 500, 99m, EventStatus.Published),
        Make("EF Core Workshop", "Workshop", Day1.AddDays(1), 30, 0m, EventStatus.Draft),
        Make("Cloud Meetup", "Meetup", Day1.AddDays(2), 80, 10m, EventStatus.Cancelled),
    }.AsQueryable();

    [Fact]
    public void TextContains_FiltersRows()
    {
        var result = Filter("title", new GridFilterModel { FilterType = "text", Type = "contains", Filter = Json("Work") });

        Assert.Equal(["EF Core Workshop"], result.Select(e => e.Title));
    }

    [Fact]
    public void NumberInRange_IsInclusive()
    {
        var result = Filter("capacity", new GridFilterModel
        {
            FilterType = "number", Type = "inRange", Filter = Json(30), FilterTo = Json(80),
        });

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void DateEquals_MatchesWholeUtcDay()
    {
        var result = Filter("startsAt", new GridFilterModel
        {
            FilterType = "date", Type = "equals", DateFrom = "2026-03-02 00:00:00",
        });

        Assert.Equal(["EF Core Workshop"], result.Select(e => e.Title));
    }

    [Fact]
    public void EnumColumn_UsesTextOperatorsOnMemberNames()
    {
        var result = Filter("status", new GridFilterModel { FilterType = "text", Type = "startsWith", Filter = Json("pub") });

        Assert.Equal(["Angular Summit"], result.Select(e => e.Title));
    }

    [Fact]
    public void CombinedConditions_WithOr_MatchesEither()
    {
        var result = Filter("category", new GridFilterModel
        {
            FilterType = "text",
            Operator = "OR",
            Conditions =
            [
                new GridFilterModel { FilterType = "text", Type = "equals", Filter = Json("Meetup") },
                new GridFilterModel { FilterType = "text", Type = "equals", Filter = Json("Workshop") },
            ],
        });

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void UnknownColumn_IsRejected()
    {
        Assert.Throws<InvalidQueryException>(() =>
            Filter("isDeleted", new GridFilterModel { FilterType = "text", Type = "equals", Filter = Json("x") }));
    }

    [Fact]
    public void UnknownOperator_IsRejected()
    {
        Assert.Throws<InvalidQueryException>(() =>
            Filter("title", new GridFilterModel { FilterType = "text", Type = "regex", Filter = Json(".*") }));
    }

    [Fact]
    public void WrongValueType_IsRejected()
    {
        Assert.Throws<InvalidQueryException>(() =>
            Filter("capacity", new GridFilterModel { FilterType = "number", Type = "equals", Filter = Json("ten") }));
    }

    [Fact]
    public void Sort_AppliesRequestedOrderThenTieBreaker()
    {
        var sorted = EventService.Columns
            .ApplySort(Data, [new GridSortModel("ticketPrice", "desc")], q => q.OrderBy(e => e.StartsAt), q => q.ThenBy(e => e.Id))
            .Select(e => e.Title)
            .ToList();

        Assert.Equal(["Angular Summit", "Cloud Meetup", "EF Core Workshop"], sorted);
    }

    [Fact]
    public void Sort_WithInvalidDirection_IsRejected()
    {
        Assert.Throws<InvalidQueryException>(() => EventService.Columns
            .ApplySort(Data, [new GridSortModel("title", "sideways")], q => q.OrderBy(e => e.Id), q => q.ThenBy(e => e.Id)));
    }

    private static List<Event> Filter(string colId, GridFilterModel filter)
        => EventService.Columns.ApplyFilters(Data, new Dictionary<string, GridFilterModel> { [colId] = filter }).ToList();

    private static JsonElement Json<TValue>(TValue value) => JsonSerializer.SerializeToElement(value);

    private static Event Make(string title, string category, DateTimeOffset start, int capacity, decimal price, EventStatus status)
        => Event.Create(title, null, category, "Main Hall", start, start.AddHours(3), capacity, price, status);
}
