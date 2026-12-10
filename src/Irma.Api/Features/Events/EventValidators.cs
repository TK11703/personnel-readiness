using FluentValidation;
using Irma.Api.Features.Personnel;

namespace Irma.Api.Features.Events;

public sealed class EventInputValidator : AbstractValidator<EventInput>
{
    public EventInputValidator()
    {
        RuleFor(e => e.Title).NotEmpty().MaximumLength(200);
        RuleFor(e => e.LocationLabel).MaximumLength(200);
        RuleFor(e => e.Address).MaximumLength(500).Must(AddressRules.HasNoControlCharacters)
            .WithMessage("'{PropertyName}' must not contain control characters.");
        RuleFor(e => e.StartsAt).NotEqual(default(DateTimeOffset)).WithMessage("Start is required.");
        RuleFor(e => e.EndsAt).GreaterThan(e => e.StartsAt).WithMessage("End must be after start.");
        RuleFor(e => e.RadiusMiles).GreaterThan(0).LessThan(1_000_000m);
        RuleFor(e => e.Location).NotNull();
        RuleFor(e => e.Location!).SetValidator(new GeoPointValidator()).When(e => e.Location is not null);
    }
}
