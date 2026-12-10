using Irma.Api.Features.Freshness;
using Irma.Api.Features.Personnel;
using Irma.Api.Features.Validation;
using Irma.Api.Security;

namespace Irma.Api.Endpoints;

public static class PersonnelEndpoints
{
    public static RouteGroupBuilder MapPersonnel(this RouteGroupBuilder group)
    {
        var personnel = group.MapGroup("/personnel");

        personnel.MapGet("", PersonnelHandlers.List).WithName("listPersonnel");
        personnel.MapGet("/stale", StalePersonnelHandler.List)
            .RequireAuthorization(Policies.UserOrAdministrator)
            .WithName("listStalePersonnel");
        personnel.MapGet("/{id:guid}", PersonnelHandlers.Get).WithName("getPerson");
        personnel.MapGet("/{id:guid}/status-history", ChangeStatusHandler.History).WithName("getStatusHistory");

        // Any signed-in User or Administrator may change a status.
        personnel.MapPut("/{id:guid}/status", ChangeStatusHandler.Change)
            .Validate<StatusChangeInput>()
            .WithName("changeStatus");

        // Managing personnel records is Administrator-only.
        personnel.MapPost("", PersonnelHandlers.Create)
            .Validate<PersonInput>()
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("createPerson");
        personnel.MapPut("/{id:guid}", PersonnelHandlers.Update)
            .Validate<PersonInput>()
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("updatePerson");
        personnel.MapPost("/address-lookup", AddressLookupHandler.Lookup)
            .Validate<AddressLookupRequest>()
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("lookupAddress");
        personnel.MapDelete("/{id:guid}", PersonnelHandlers.Remove)
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("removePerson");

        return group;
    }
}
