using EventManagement.Domain.Events;
using FluentValidation;

namespace EventManagement.Application.Events;

public class CreateEventRequestValidator : AbstractValidator<CreateEventRequest>
{
    public CreateEventRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(Event.TitleMaxLength);
        RuleFor(x => x.Description).MaximumLength(Event.DescriptionMaxLength);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(Event.CategoryMaxLength);
        RuleFor(x => x.Venue).NotEmpty().MaximumLength(Event.VenueMaxLength);
        RuleFor(x => x.StartsAt).NotEmpty();
        RuleFor(x => x.EndsAt).NotEmpty().GreaterThan(x => x.StartsAt).WithMessage("End must be after start.");
        RuleFor(x => x.Capacity).InclusiveBetween(0, Event.MaxCapacity);
        RuleFor(x => x.TicketPrice).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true);
        RuleFor(x => x.Status).IsInEnum();
    }
}

public sealed class UpdateEventRequestValidator : AbstractValidator<UpdateEventRequest>
{
    public UpdateEventRequestValidator()
    {
        Include(new CreateEventRequestValidator());
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("rowVersion is required for updates.");
    }
}
