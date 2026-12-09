using EventManagement.Application.Common.Grid;

namespace EventManagement.Application.Events;

public interface IEventService
{
    Task<GridResult<EventListItemDto>> SearchAsync(GridRequest request, CancellationToken cancellationToken);

    Task<EventDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<EventDto> CreateAsync(CreateEventRequest request, CancellationToken cancellationToken);

    Task<EventDto> UpdateAsync(Guid id, UpdateEventRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
