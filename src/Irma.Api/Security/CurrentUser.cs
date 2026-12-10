using System.Security.Claims;

namespace Irma.Api.Security;

/// <summary>The signed-in user, read from the validated token claims.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public Guid ObjectId =>
        Guid.TryParse(Find("oid", "http://schemas.microsoft.com/identity/claims/objectidentifier"), out var id)
            ? id
            : Guid.Empty;

    public string? Email => Find("preferred_username", "email", "upn", ClaimTypes.Email);

    public string DisplayName => Find("name", ClaimTypes.Name) ?? Email ?? "Unknown";

    public IReadOnlyList<string> KnownRoles =>
        Principal.FindAll("roles").Concat(Principal.FindAll(ClaimTypes.Role))
            .Select(c => c.Value)
            .Where(r => r is Roles.User or Roles.Administrator)
            .Distinct()
            .ToList();

    private string? Find(params string[] claimTypes) =>
        claimTypes.Select(t => Principal.FindFirst(t)?.Value).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
