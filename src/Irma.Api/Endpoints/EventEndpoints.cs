using Irma.Api.Features.Events;
using Irma.Api.Features.Validation;
using Irma.Api.Security;

namespace Irma.Api.Endpoints;

public static class EventEndpoints
{
    public static RouteGroupBuilder MapEvents(this RouteGroupBuilder group)
    {
        var events = group.MapGroup("/events");

        events.MapGet("", EventHandlers.List).WithName("listEvents");
        events.MapGet("/{id:guid}", EventHandlers.Get).WithName("getEvent");

        // Scheduling is Administrator-only.
        events.MapPost("", EventHandlers.Create)
            .Validate<EventInput>()
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("createEvent");
        events.MapPut("/{id:guid}", EventHandlers.Update)
            .Validate<EventInput>()
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("updateEvent");
        events.MapPost("/{id:guid}/cancel", EventHandlers.Cancel)
            .RequireAuthorization(Policies.AdministratorOnly)
            .WithName("cancelEvent");

        return group;
    }
}
