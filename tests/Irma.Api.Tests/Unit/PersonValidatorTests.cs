using FluentValidation.TestHelper;
using Irma.Api.Domain;
using Irma.Api.Features;
using Irma.Api.Features.Personnel;

namespace Irma.Api.Tests.Unit;

public class PersonValidatorTests
{
    private readonly PersonInputValidator _person = new();
    private readonly AddressLookupRequestValidator _lookup = new();
    private readonly StatusChangeInputValidator _status = new();

    private static PersonInput ValidPerson() => new("Ada", "ada@example.test", null, null);

    [Fact]
    public void Valid_person_passes() => _person.TestValidate(ValidPerson()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void DisplayName_is_required_and_at_most_200_characters()
    {
        _person.TestValidate(ValidPerson() with { DisplayName = "" }).ShouldHaveValidationErrorFor(p => p.DisplayName);
        _person.TestValidate(ValidPerson() with { DisplayName = new string('a', 201) }).ShouldHaveValidationErrorFor(p => p.DisplayName);
        _person.TestValidate(ValidPerson() with { DisplayName = new string('a', 200) }).ShouldNotHaveValidationErrorFor(p => p.DisplayName);
    }

    [Fact]
    public void Email_must_be_valid_and_at_most_320_characters()
    {
        _person.TestValidate(ValidPerson() with { Email = "" }).ShouldHaveValidationErrorFor(p => p.Email);
        _person.TestValidate(ValidPerson() with { Email = "not-an-email" }).ShouldHaveValidationErrorFor(p => p.Email);
        _person.TestValidate(ValidPerson() with { Email = new string('a', 320) + "@x.test" }).ShouldHaveValidationErrorFor(p => p.Email);
    }

    [Fact]
    public void Address_is_optional_and_at_most_500_characters()
    {
        _person.TestValidate(ValidPerson() with { Address = null }).ShouldNotHaveValidationErrorFor(p => p.Address);
        _person.TestValidate(ValidPerson() with { Address = "" }).ShouldNotHaveValidationErrorFor(p => p.Address);
        _person.TestValidate(ValidPerson() with { Address = "   " }).ShouldNotHaveValidationErrorFor(p => p.Address);
        _person.TestValidate(ValidPerson() with { Address = new string('a', 500) }).ShouldNotHaveValidationErrorFor(p => p.Address);
        _person.TestValidate(ValidPerson() with { Address = new string('a', 501) }).ShouldHaveValidationErrorFor(p => p.Address);
    }

    [Theory]
    [InlineData("1 Main St\u0000")]
    [InlineData("1 Main St\u0007")]
    [InlineData("1 Main St\u007f")]
    public void Address_must_not_contain_control_characters(string address)
    {
        _person.TestValidate(ValidPerson() with { Address = address }).ShouldHaveValidationErrorFor(p => p.Address);
    }

    [Fact]
    public void Address_may_contain_line_breaks_and_tabs_from_pasted_text()
    {
        _person.TestValidate(ValidPerson() with { Address = "1 Main St\r\nTown\tST" }).ShouldNotHaveValidationErrorFor(p => p.Address);
    }

    [Fact]
    public void Lookup_requires_an_address_of_at_most_500_characters()
    {
        _lookup.TestValidate(new AddressLookupRequest("")).ShouldHaveValidationErrorFor(r => r.Address);
        _lookup.TestValidate(new AddressLookupRequest("   ")).ShouldHaveValidationErrorFor(r => r.Address);
        _lookup.TestValidate(new AddressLookupRequest(new string('a', 501))).ShouldHaveValidationErrorFor(r => r.Address);
        _lookup.TestValidate(new AddressLookupRequest(new string('a', 500))).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Status_change_requires_a_status()
    {
        _status.TestValidate(new StatusChangeInput(null, null)).ShouldHaveValidationErrorFor(s => s.Status);
        _status.TestValidate(new StatusChangeInput(ReadinessStatus.Red, null)).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Status_change_note_is_at_most_1000_characters()
    {
        _status.TestValidate(new StatusChangeInput(ReadinessStatus.Red, new string('n', 1001))).ShouldHaveValidationErrorFor(s => s.Note);
        _status.TestValidate(new StatusChangeInput(ReadinessStatus.Red, new string('n', 1000))).ShouldNotHaveValidationErrorFor(s => s.Note);
    }
}
