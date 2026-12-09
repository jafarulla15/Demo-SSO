using EventManagement.Api.Security;
using EventManagement.Application.Common.Grid;
using EventManagement.Application.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Controllers;

/// <summary>CRUD and grid search for events. Thin by design: all logic lives in <see cref="IEventService"/>.</summary>
[ApiController]
[Route("api/v1/events")]
[Authorize(Policy = Policies.EventsRead)]
[Produces("application/json")]
public sealed class EventsController(IEventService events) : ControllerBase
{
    /// <summary>
    /// Returns one block of rows for the AG Grid Infinite Row Model.
    /// POST (not GET) because the AG Grid filter model is a nested JSON object; the call is safe and idempotent.
    /// </summary>
    [HttpPost("search")]
    [ProducesResponseType<GridResult<EventListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<GridResult<EventListItemDto>> Search([FromBody] GridRequest request, CancellationToken ct)
        => events.SearchAsync(request, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EventDto> Get(Guid id, CancellationToken ct)
        => events.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.EventsWrite)]
    [ProducesResponseType<EventDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EventDto>> Create([FromBody] CreateEventRequest request, CancellationToken ct)
    {
        var created = await events.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.EventsWrite)]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<EventDto> Update(Guid id, [FromBody] UpdateEventRequest request, CancellationToken ct)
        => events.UpdateAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.EventsWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await events.DeleteAsync(id, ct);
        return NoContent();
    }
}
