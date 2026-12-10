using FluentValidation;

namespace Irma.Api.Features.Personnel;

public sealed class GeoPointValidator : AbstractValidator<GeoPoint>
{
    public GeoPointValidator()
    {
        RuleFor(g => g.Latitude).InclusiveBetween(-90, 90);
        RuleFor(g => g.Longitude).InclusiveBetween(-180, 180);
    }
}

public sealed class PersonInputValidator : AbstractValidator<PersonInput>
{
    public PersonInputValidator()
    {
        RuleFor(p => p.DisplayName).NotEmpty().MaximumLength(200);
        RuleFor(p => p.Email).NotEmpty().MaximumLength(320).EmailAddress();
        RuleFor(p => p.Status).IsInEnum().When(p => p.Status.HasValue);
        RuleFor(p => p.Address).MaximumLength(500).Must(AddressRules.HasNoControlCharacters)
            .WithMessage("'{PropertyName}' must not contain control characters.");
    }
}

public sealed class AddressLookupRequestValidator : AbstractValidator<AddressLookupRequest>
{
    public AddressLookupRequestValidator()
    {
        RuleFor(r => r.Address).NotEmpty().MaximumLength(500).Must(AddressRules.HasNoControlCharacters)
            .WithMessage("'{PropertyName}' must not contain control characters.");
    }
}

internal static class AddressRules
{
    /// <summary>Line breaks and tabs are allowed because addresses are often pasted from other documents.</summary>
    public static bool HasNoControlCharacters(string? address) =>
        address is null || !address.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n'));
}

public sealed class StatusChangeInputValidator : AbstractValidator<StatusChangeInput>
{
    public StatusChangeInputValidator()
    {
        RuleFor(s => s.Status).NotNull().IsInEnum();
        RuleFor(s => s.Note).MaximumLength(1000);
    }
}
