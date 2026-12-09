using System.Linq.Expressions;
using EventManagement.Application.Abstractions;
using EventManagement.Application.Common.Exceptions;
using EventManagement.Application.Common.Grid;
using EventManagement.Domain.Events;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Application.Events;

internal sealed class EventService(
    IApplicationDbContext db,
    IValidator<GridRequest> gridValidator,
    IValidator<CreateEventRequest> createValidator,
    IValidator<UpdateEventRequest> updateValidator) : IEventService
{
    /// <summary>The only columns a client may sort or filter on. Keys match AG Grid colIds (camelCase).</summary>
    internal static readonly GridColumnMap<Event> Columns = new GridColumnMap<Event>()
        .Text("title", e => e.Title)
        .Text("category", e => e.Category)
        .Text("venue", e => e.Venue)
        .Date("startsAt", e => e.StartsAt)
        .Date("endsAt", e => e.EndsAt)
        .Number("capacity", e => e.Capacity)
        .Number("ticketPrice", e => e.TicketPrice)
        .Enum("status", e => e.Status)
        .Date("updatedAt", e => e.UpdatedAt)
        .Text("updatedBy", e => e.UpdatedBy);

    private static readonly Expression<Func<Event, EventListItemDto>> ToListItem = e => new EventListItemDto(
        e.Id, e.Title, e.Category, e.Venue, e.StartsAt, e.EndsAt, e.Capacity, e.TicketPrice, e.Status, e.UpdatedAt, e.UpdatedBy);

    private static readonly Expression<Func<Event, EventDto>> ToDto = e => new EventDto(
        e.Id, e.Title, e.Description, e.Category, e.Venue, e.StartsAt, e.EndsAt, e.Capacity, e.TicketPrice, e.Status,
        e.CreatedAt, e.CreatedBy, e.UpdatedAt, e.UpdatedBy, e.RowVersion);

    public async Task<GridResult<EventListItemDto>> SearchAsync(GridRequest request, CancellationToken cancellationToken)
    {
        await gridValidator.ValidateAndThrowAsync(request, cancellationToken);

        var query = db.Events.AsNoTracking();
        query = ApplyQuickSearch(query, request.QuickSearch);
        query = Columns.ApplyFilters(query, request.FilterModel);

        var total = await query.CountAsync(cancellationToken);

        var rows = await Columns
            .ApplySort(query, request.SortModel, q => q.OrderByDescending(e => e.StartsAt), q => q.ThenBy(e => e.Id))
            .Skip(request.StartRow)
            .Take(request.EndRow - request.StartRow)
            .Select(ToListItem)
            .ToListAsync(cancellationToken);

        return new GridResult<EventListItemDto>(rows, total);
    }

    public async Task<EventDto> GetAsync(Guid id, CancellationToken cancellationToken)
        => await db.Events.AsNoTracking().Where(e => e.Id == id).Select(ToDto).SingleOrDefaultAsync(cancellationToken)
           ?? throw new NotFoundException(nameof(Event), id);

    public async Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken)
    {
        await createValidator.ValidateAndThrowAsync(request, cancellationToken);

        var entity = Event.Create(
            request.Title, request.Description, request.Category, request.Venue,
            request.StartsAt, request.EndsAt, request.Capacity, request.TicketPrice, request.Status);

        db.Events.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(entity.Id, cancellationToken);
    }

    public async Task<EventDto> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken cancellationToken)
    {
        await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var entity = await db.Events.SingleOrDefaultAsync(e => e.Id == id, cancellationToken)
                     ?? throw new NotFoundException(nameof(Event), id);

        // Compare against the version the client read, not the one just loaded, so a stale edit fails.
        db.Entry(entity).Property(e => e.RowVersion).OriginalValue = request.RowVersion;

        entity.Update(
            request.Title, request.Description, request.Category, request.Venue,
            request.StartsAt, request.EndsAt, request.Capacity, request.TicketPrice, request.Status);

        await SaveWithConcurrencyCheckAsync(cancellationToken);
        return await GetAsync(entity.Id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var entity = await db.Events.SingleOrDefaultAsync(e => e.Id == id, cancellationToken)
                     ?? throw new NotFoundException(nameof(Event), id);

        // Converted to a soft delete by the persistence layer.
        db.Events.Remove(entity);
        await SaveWithConcurrencyCheckAsync(cancellationToken);
    }

    private static IQueryable<Event> ApplyQuickSearch(IQueryable<Event> query, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return query;
        }

        var term = search.Trim();
        return query.Where(e =>
            e.Title.Contains(term) ||
            e.Category.Contains(term) ||
            e.Venue.Contains(term) ||
            (e.Description != null && e.Description.Contains(term)));
    }

    private async Task SaveWithConcurrencyCheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(
                "The event was modified by another user. Reload it and try again.", ex);
        }
    }
}
