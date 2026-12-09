using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventManagement.Api.IntegrationTests.Infrastructure;
using EventManagement.Application.Common.Grid;
using EventManagement.Application.Events;
using EventManagement.Domain.Events;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Api.IntegrationTests;

[Collection(nameof(SharedApiHost))]
public sealed class EventsApiTests(ApiFactory factory)
{
    private const string Url = "/api/v1/events";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateTimeOffset Start = new(2027, 6, 1, 9, 0, 0, TimeSpan.Zero);

    // ---- Authentication / authorization ------------------------------------------------------

    [SqlServerFact]
    public async Task Search_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().PostAsJsonAsync($"{Url}/search", new GridRequest(), Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Create_AsReadOnlyUser_Returns403()
    {
        var client = factory.CreateClientFor("reader@test.local");

        var response = await client.PostAsJsonAsync(Url, NewEvent("Forbidden"), Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [SqlServerFact]
    public async Task Search_AsReadOnlyUser_IsAllowed()
    {
        var client = factory.CreateClientFor("reader@test.local");

        var response = await client.PostAsJsonAsync($"{Url}/search", new GridRequest(), Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- CRUD lifecycle --------------------------------------------------------------------------

    [SqlServerFact]
    public async Task Crud_Lifecycle_WithConcurrencyAndSoftDelete()
    {
        var client = factory.CreateClientFor("manager@test.local", "EventManager");

        // Create
        var createResponse = await client.PostAsJsonAsync(Url, NewEvent("Lifecycle"), Json);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = (await createResponse.Content.ReadFromJsonAsync<EventDto>(Json))!;
        Assert.Equal("manager@test.local", created.CreatedBy);
        Assert.NotEmpty(created.RowVersion);

        // Update with the current version succeeds
        var update = ToUpdate(created) with { Title = "Lifecycle (renamed)" };
        var updateResponse = await client.PutAsJsonAsync($"{Url}/{created.Id}", update, Json);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = (await updateResponse.Content.ReadFromJsonAsync<EventDto>(Json))!;
        Assert.Equal("Lifecycle (renamed)", updated.Title);
        Assert.Equal("manager@test.local", updated.UpdatedBy);

        // Update with the stale version is rejected
        var staleResponse = await client.PutAsJsonAsync($"{Url}/{created.Id}", update with { Title = "Stale" }, Json);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);

        // Delete → 204, then invisible to the API
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{created.Id}")).StatusCode);

        // ...but still in the database as a soft-deleted, audited row
        var row = await factory.WithDbAsync(db => db.Events.IgnoreQueryFilters().SingleAsync(e => e.Id == created.Id));
        Assert.True(row.IsDeleted);
        Assert.Equal("manager@test.local", row.DeletedBy);
    }

    // ---- Validation / errors ---------------------------------------------------------------------

    [SqlServerFact]
    public async Task Create_WithInvalidBody_Returns400WithFieldErrors()
    {
        var client = factory.CreateClientFor("manager@test.local", "EventManager");

        var response = await client.PostAsJsonAsync(Url, NewEvent("") with { EndsAt = Start.AddHours(-1) }, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json);
        Assert.Contains("title", problem!.Errors.Keys);
        Assert.Contains("endsAt", problem.Errors.Keys);
    }

    [SqlServerFact]
    public async Task Search_OnUnknownColumn_Returns400()
    {
        var client = factory.CreateClientFor("reader@test.local");
        var request = new GridRequest { SortModel = [new GridSortModel("isDeleted", "asc")] };

        var response = await client.PostAsJsonAsync($"{Url}/search", request, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Grid search against real SQL Server -------------------------------------------------

    [SqlServerFact]
    public async Task Search_AppliesQuickSearchFiltersSortAndPaging()
    {
        var client = factory.CreateClientFor("manager@test.local", "EventManager");
        var tag = $"tag{Guid.NewGuid():N}"[..12];
        foreach (var (capacity, offsetDays) in new[] { (10, 0), (50, 1), (90, 2), (500, 3) })
        {
            var body = NewEvent($"{tag} capacity {capacity}") with { Capacity = capacity, StartsAt = Start.AddDays(offsetDays), EndsAt = Start.AddDays(offsetDays).AddHours(2) };
            (await client.PostAsJsonAsync(Url, body, Json)).EnsureSuccessStatusCode();
        }

        var request = new GridRequest
        {
            StartRow = 0,
            EndRow = 2,
            QuickSearch = tag.ToUpperInvariant(), // SQL collation is case-insensitive
            SortModel = [new GridSortModel("capacity", "desc")],
            FilterModel = new Dictionary<string, GridFilterModel>
            {
                ["capacity"] = new()
                {
                    FilterType = "number",
                    Type = "lessThan",
                    Filter = JsonSerializer.SerializeToElement(100),
                },
            },
        };

        var response = await client.PostAsJsonAsync($"{Url}/search", request, Json);
        response.EnsureSuccessStatusCode();
        var result = (await response.Content.ReadFromJsonAsync<GridResult<EventListItemDto>>(Json))!;

        Assert.Equal(3, result.TotalCount);                                  // 500 filtered out
        Assert.Equal([90, 50], result.Rows.Select(r => r.Capacity));         // first block of 2, sorted desc
    }

    private static CreateEventRequest NewEvent(string title) => new()
    {
        Title = title,
        Description = "Integration test event",
        Category = "Workshop",
        Venue = "Test Lab",
        StartsAt = Start,
        EndsAt = Start.AddHours(3),
        Capacity = 25,
        TicketPrice = 10m,
        Status = EventStatus.Published,
    };

    private static UpdateEventRequest ToUpdate(EventDto e) => new()
    {
        Title = e.Title,
        Description = e.Description,
        Category = e.Category,
        Venue = e.Venue,
        StartsAt = e.StartsAt,
        EndsAt = e.EndsAt,
        Capacity = e.Capacity,
        TicketPrice = e.TicketPrice,
        Status = e.Status,
        RowVersion = e.RowVersion,
    };
}

/// <summary>One database + host for all integration tests (fast; tests use unique data).</summary>
[CollectionDefinition(nameof(SharedApiHost))]
public sealed class SharedApiHost : ICollectionFixture<ApiFactory>;
