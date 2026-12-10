using Microsoft.AspNetCore.Authorization;

namespace Irma.Api.Security;

public static class Roles
{
    public const string User = "User";
    public const string Administrator = "Administrator";
}

public static class Policies
{
    public const string UserOrAdministrator = nameof(UserOrAdministrator);
    public const string AdministratorOnly = nameof(AdministratorOnly);

    /// <summary>Role claims come from Entra app roles; an Administrator satisfies both policies.</summary>
    public static void AddIrmaPolicies(this AuthorizationOptions options)
    {
        options.AddPolicy(UserOrAdministrator, p => p.RequireAuthenticatedUser().RequireRole(Roles.User, Roles.Administrator));
        options.AddPolicy(AdministratorOnly, p => p.RequireAuthenticatedUser().RequireRole(Roles.Administrator));
        options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    }
}
