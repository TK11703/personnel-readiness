#Requires -Version 7.0
<#
.SYNOPSIS
    Creates (or updates) the two Microsoft Entra ID app registrations IRMA needs.

.DESCRIPTION
    IRMA API  - exposes the scope "access_as_user" and the app roles "User" and "Administrator".
    IRMA Web  - single-page application (auth code + PKCE) that is pre-authorized to call the API,
                so users are never asked to consent.

    The script is idempotent: existing registrations are found by display name and brought back to
    the desired state. Scope and role IDs are kept, so existing role assignments survive a re-run.
    The script owns the API registration's scopes, roles and pre-authorized clients, and the SPA
    registration's redirect URIs and API permissions; changes made to those in the portal are
    overwritten (redirect URIs already on the SPA are kept).

    No secrets are created. Requires the Azure CLI, signed in (az login) to the target tenant, with
    permission to create app registrations (for example the Application Developer role).

.PARAMETER Cloud
    Azure cloud to target; switches the Azure CLI to it (run az login afterwards if prompted).
    Omit to use the cloud the Azure CLI is already set to. For Azure Government use AzureUSGovernment.

.PARAMETER LocalRedirectUri
    Redirect URI for local development. Must match the fixed port in src/Irma.AppHost/AppHost.cs.

.PARAMETER WebUri
    The deployed web app URL (the WEB_URI output of `azd provision`). Added as a redirect URI.
    Re-run the script with this value after the first provision.

.PARAMETER AssignCurrentUserAsAdministrator
    Assigns the signed-in user to the Administrator app role.

.PARAMETER RequireUserAssignment
    Only users and groups assigned a role on the API's enterprise application can sign in.

.PARAMETER ConfigureUserSecrets
    Stores the four AppHost parameters in the AppHost's user secrets for local runs.

.EXAMPLE
    ./setup-app-registrations.ps1 -AssignCurrentUserAsAdministrator -ConfigureUserSecrets

.EXAMPLE
    az cloud set --name AzureUSGovernment; az login
    ./setup-app-registrations.ps1 -Cloud AzureUSGovernment -AssignCurrentUserAsAdministrator -ConfigureUserSecrets

.EXAMPLE
    ./setup-app-registrations.ps1 -WebUri https://web.example.azurecontainerapps.io
#>
[CmdletBinding()]
param(
    [ValidateSet('AzureCloud', 'AzureUSGovernment')][string] $Cloud,
    [string] $ApiDisplayName = 'IRMA API',
    [string] $WebDisplayName = 'IRMA Web',
    [string] $LocalRedirectUri = 'http://localhost:5173/',
    [string] $WebUri,
    [string[]] $AdditionalRedirectUris = @(),
    [switch] $AssignCurrentUserAsAdministrator,
    [switch] $RequireUserAssignment,
    [switch] $ConfigureUserSecrets
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

$ScopeValue = 'access_as_user'

if ($Cloud) { Use-AzureCloud $Cloud }
$account = Assert-AzureCli
$cloudInfo = Get-AzureCloudInfo
$tenantId = $account.tenantId
Write-Host "Cloud: $($cloudInfo.Name)  Tenant: $tenantId ($($account.user.name))"

# Both registrations are created first because each needs the other's ID.
function Get-OrCreateApplication([string] $DisplayName) {
    $app = Find-Application $DisplayName
    if ($app) {
        Write-Host "Found '$DisplayName' ($($app.appId))"
        return $app
    }
    Write-Host "Creating '$DisplayName'"
    return Invoke-Graph POST '/applications' @{ displayName = $DisplayName; signInAudience = 'AzureADMyOrg' }
}

function Get-OrCreateServicePrincipal([string] $AppId) {
    $existing = Find-ServicePrincipal $AppId
    if ($existing) { return $existing }

    # A new application can take a few seconds to become visible to the service principal endpoint.
    for ($attempt = 1; $attempt -le 6; $attempt++) {
        try { return Invoke-Graph POST '/servicePrincipals' @{ appId = $AppId } }
        catch {
            if ($attempt -eq 6) { throw }
            Start-Sleep -Seconds 5
        }
    }
}

$api = Get-OrCreateApplication $ApiDisplayName
$web = Get-OrCreateApplication $WebDisplayName

# Reuse existing IDs so role assignments and consent are not invalidated on a re-run.
$scopeId = ($api.api.oauth2PermissionScopes | Where-Object value -eq $ScopeValue | Select-Object -First 1)?.id ?? [guid]::NewGuid().ToString()
$userRoleId = ($api.appRoles | Where-Object value -eq 'User' | Select-Object -First 1)?.id ?? [guid]::NewGuid().ToString()
$adminRoleId = ($api.appRoles | Where-Object value -eq 'Administrator' | Select-Object -First 1)?.id ?? [guid]::NewGuid().ToString()

Write-Host 'Configuring the API registration'
Invoke-Graph PATCH "/applications/$($api.id)" @{
    identifierUris = @("api://$($api.appId)")
    api            = @{
        requestedAccessTokenVersion = 2
        oauth2PermissionScopes      = @(@{
                id                      = $scopeId
                value                   = $ScopeValue
                type                    = 'User'
                isEnabled               = $true
                adminConsentDisplayName = 'Access IRMA'
                adminConsentDescription = 'Allows the app to access IRMA on behalf of the signed-in user.'
                userConsentDisplayName  = 'Access IRMA'
                userConsentDescription  = 'Allows the app to access IRMA on your behalf.'
            })
    }
    appRoles       = @(
        @{
            id                 = $userRoleId
            value              = 'User'
            displayName        = 'User'
            description        = 'Can view personnel, events and the dashboard, and change readiness status.'
            allowedMemberTypes = @('User')
            isEnabled          = $true
        },
        @{
            id                 = $adminRoleId
            value              = 'Administrator'
            displayName        = 'Administrator'
            description        = 'Full access, including managing personnel and events.'
            allowedMemberTypes = @('User')
            isEnabled          = $true
        })
} | Out-Null

# Graph only accepts a pre-authorized client for a scope that already exists, so this is a second request.
Invoke-Graph PATCH "/applications/$($api.id)" @{
    api = @{
        preAuthorizedApplications = @(@{
                appId                  = $web.appId
                delegatedPermissionIds = @($scopeId)
            })
    }
} | Out-Null

Write-Host 'Configuring the web (SPA) registration'
$redirectUris = @($web.spa.redirectUris) + $LocalRedirectUri + $WebUri + $AdditionalRedirectUris |
    Where-Object { $_ } | Select-Object -Unique
Invoke-Graph PATCH "/applications/$($web.id)" @{
    spa                    = @{ redirectUris = @($redirectUris) }
    requiredResourceAccess = @(@{
            resourceAppId  = $api.appId
            resourceAccess = @(@{ id = $scopeId; type = 'Scope' })
        })
} | Out-Null

$apiSp = Get-OrCreateServicePrincipal $api.appId
Get-OrCreateServicePrincipal $web.appId | Out-Null

if ($RequireUserAssignment) {
    Write-Host 'Requiring role assignment to sign in'
    Invoke-Graph PATCH "/servicePrincipals/$($apiSp.id)" @{ appRoleAssignmentRequired = $true } | Out-Null
}

if ($AssignCurrentUserAsAdministrator) {
    $userObjectId = az ad signed-in-user show --query id -o tsv --only-show-errors
    if ($LASTEXITCODE -ne 0 -or -not $userObjectId) {
        throw 'Could not read the signed-in user. Assign the Administrator role in the portal instead (Enterprise applications > IRMA API > Users and groups).'
    }
    $assignments = Invoke-Graph GET "/servicePrincipals/$($apiSp.id)/appRoleAssignedTo"
    $already = @($assignments.value | Where-Object { $_.principalId -eq $userObjectId -and $_.appRoleId -eq $adminRoleId })
    if ($already.Count -eq 0) {
        Write-Host 'Assigning the Administrator role to the signed-in user'
        Invoke-Graph POST "/servicePrincipals/$($apiSp.id)/appRoleAssignedTo" @{
            principalId = $userObjectId
            resourceId  = $apiSp.id
            appRoleId   = $adminRoleId
        } | Out-Null
    }
    else {
        Write-Host 'Signed-in user already has the Administrator role'
    }
}

$apiScope = "api://$($api.appId)/$ScopeValue"

if ($ConfigureUserSecrets) {
    $appHostProject = (Resolve-Path (Join-Path $PSScriptRoot '../../src/Irma.AppHost')).Path
    Write-Host "Writing AppHost user secrets ($appHostProject)"
    $secrets = [ordered]@{
        'Parameters:entra-authority-host' = $cloudInfo.AuthorityHost
        'Parameters:entra-tenant-id'     = $tenantId
        'Parameters:entra-api-client-id' = $api.appId
        'Parameters:entra-web-client-id' = $web.appId
        'Parameters:entra-api-scope'     = $apiScope
    }
    foreach ($name in $secrets.Keys) {
        dotnet user-secrets set $name $secrets[$name] --project $appHostProject | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Failed to set user secret $name." }
    }
}

Write-Host ''
Write-Host 'Done. Values (identifiers only, no secrets):'
Write-Host "  Tenant ID        $tenantId"
Write-Host "  Authority host   $($cloudInfo.AuthorityHost)"
Write-Host "  API client ID    $($api.appId)"
Write-Host "  Web client ID    $($web.appId)"
Write-Host "  API scope        $apiScope"
Write-Host "  Redirect URIs    $($redirectUris -join ', ')"
Write-Host ''
Write-Host 'GitHub "production" environment variables for the deploy workflow:'
Write-Host "  ENTRA_TENANT_ID=$tenantId"
Write-Host "  ENTRA_API_CLIENT_ID=$($api.appId)"
Write-Host "  ENTRA_WEB_CLIENT_ID=$($web.appId)"
Write-Host "  ENTRA_API_SCOPE=$apiScope"
Write-Host ''
Write-Host 'Next: assign users the "User" or "Administrator" role under Enterprise applications > IRMA API > Users and groups.'
if (-not $WebUri) {
    Write-Host 'After the first deployment, re-run with -WebUri <WEB_URI> to add the deployed redirect URI.'
}

[pscustomobject]@{
    Cloud         = $cloudInfo.Name
    AuthorityHost = $cloudInfo.AuthorityHost
    TenantId      = $tenantId
    ApiClientId   = $api.appId
    WebClientId   = $web.appId
    ApiScope      = $apiScope
}
