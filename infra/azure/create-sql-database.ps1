<#
.SYNOPSIS
    Creates the cheapest Azure SQL server and an EMPTY "irma" database for IRMA.

.DESCRIPTION
    - Tries the Azure SQL Database free offer first (serverless, auto-pauses when the monthly free
      allowance is used up, one per subscription). If the offer is not available in the cloud or
      subscription, it falls back to the Basic tier (5 DTU, about $5 a month).
    - Microsoft Entra-only authentication: there is no SQL login or password. The signed-in user is
      the server's Entra administrator, which is who runs infra/sql/grant-identities.sql afterwards.
    - The database is created empty. The deployment pipeline applies the EF Core migrations.
    - Idempotent: existing resources are reused.

    Requires the Azure CLI, signed in (az login) to the target cloud and subscription.

.PARAMETER Location
    Azure region, for example usgovvirginia or eastus2. Must offer Azure SQL for your subscription.

.PARAMETER Tier
    Auto (default) tries the free offer, then Basic. Free fails if the offer is unavailable. Basic skips the offer.

.PARAMETER AllowAzureServices
    Adds the "allow Azure services" firewall rule (0.0.0.0). Needed for the Container Apps and the
    GitHub-hosted runner in the deployment to reach the server without private networking. It lets any
    Azure-hosted client reach the endpoint, so authentication stays the control; use private endpoints
    for stricter isolation.

.EXAMPLE
    ./create-sql-database.ps1 -Cloud AzureUSGovernment -Location usgovvirginia -AllowAzureServices
#>
#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('AzureCloud', 'AzureUSGovernment', 'AzureChinaCloud')][string] $Cloud,
    [Parameter(Mandatory)][string] $Location,
    [string] $SubscriptionId,
    [string] $ResourceGroup = 'rg-irma-data',
    [string] $ServerName,
    [string] $DatabaseName = 'irma',
    [ValidateSet('Auto', 'Free', 'Basic')][string] $Tier = 'Auto',
    [string] $ClientIpAddress,
    [switch] $AllowAzureServices
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

# Runs the Azure CLI and returns parsed JSON; a non-zero exit code is a terminating error.
function Invoke-AzJson {
    param([Parameter(Mandatory)][string[]] $Arguments)

    $output = & az @Arguments --only-show-errors -o json
    if ($LASTEXITCODE -ne 0) { throw "az $($Arguments[0..2] -join ' ') failed." }
    $text = ($output -join "`n").Trim()
    if ($text) { return $text | ConvertFrom-Json }
}

if ($Cloud) { Use-AzureCloud $Cloud }
$account = Assert-AzureCli
if ($SubscriptionId) {
    az account set --subscription $SubscriptionId --only-show-errors
    if ($LASTEXITCODE -ne 0) { throw "Could not select subscription $SubscriptionId." }
    $account = Assert-AzureCli
}
$cloudInfo = Get-AzureCloudInfo
Write-Host "Cloud: $($cloudInfo.Name)  Subscription: $($account.name) ($($account.id))"

# Server names are global: derive a stable, unique default from the subscription and resource group.
if (-not $ServerName) {
    $sha = [System.Security.Cryptography.SHA1]::HashData([Text.Encoding]::UTF8.GetBytes("$($account.id)/$ResourceGroup"))
    $ServerName = 'sql-irma-' + ([BitConverter]::ToString($sha).Replace('-', '').ToLowerInvariant().Substring(0, 8))
}
if ($ServerName -notmatch '^[a-z0-9][a-z0-9-]{0,61}[a-z0-9]$') {
    throw "Server name '$ServerName' is invalid (lowercase letters, numbers and hyphens)."
}

$providerState = az provider show --namespace Microsoft.Sql --query registrationState -o tsv --only-show-errors
if ($providerState -ne 'Registered') {
    Write-Host 'Registering the Microsoft.Sql resource provider (one time)'
    az provider register --namespace Microsoft.Sql --wait --only-show-errors
    if ($LASTEXITCODE -ne 0) { throw 'Could not register Microsoft.Sql.' }
}

Write-Host "Resource group: $ResourceGroup ($Location)"
# An existing group is reused as is: its region does not constrain where the server can go.
$groupExists = (az group exists --name $ResourceGroup --only-show-errors) -eq 'true'
if (-not $groupExists) {
    Invoke-AzJson @('group', 'create', '--name', $ResourceGroup, '--location', $Location) | Out-Null
}

# The signed-in user becomes the Entra administrator: no SQL password exists.
$me = Invoke-AzJson @('ad', 'signed-in-user', 'show')
$adminName = if ($me.userPrincipalName) { $me.userPrincipalName } else { $me.displayName }

az sql server show --resource-group $ResourceGroup --name $ServerName --only-show-errors -o none 2>$null
if ($LASTEXITCODE -eq 0) {
    Write-Host "Server $ServerName already exists"
}
else {
    Write-Host "Creating server $ServerName (Entra-only authentication, admin: $adminName)"
    try {
        Invoke-AzJson @(
            'sql', 'server', 'create', '--resource-group', $ResourceGroup, '--name', $ServerName, '--location', $Location,
            '--enable-ad-only-auth', '--external-admin-principal-type', 'User',
            '--external-admin-name', $adminName, '--external-admin-sid', $me.id,
            '--minimal-tls-version', '1.2'
        ) | Out-Null
    }
    catch {
        Write-Warning "Server creation failed in '$Location'. If the region is not accepting new SQL servers, re-run with another -Location (for example usgovarizona or usgovtexas in Azure Government)."
        throw
    }
}
$server = Invoke-AzJson @('sql', 'server', 'show', '--resource-group', $ResourceGroup, '--name', $ServerName)

# Firewall: this machine, and optionally Azure-hosted clients.
if (-not $ClientIpAddress) {
    try { $ClientIpAddress = (Invoke-RestMethod -Uri 'https://api.ipify.org' -TimeoutSec 10).Trim() }
    catch { Write-Warning 'Could not detect this machine''s public IP; pass -ClientIpAddress to add a firewall rule for it.' }
}
if ($ClientIpAddress) {
    Write-Host "Firewall rule for this machine ($ClientIpAddress)"
    Invoke-AzJson @('sql', 'server', 'firewall-rule', 'create', '--resource-group', $ResourceGroup, '--server', $ServerName,
        '--name', 'client-ip', '--start-ip-address', $ClientIpAddress, '--end-ip-address', $ClientIpAddress) | Out-Null
}
if ($AllowAzureServices) {
    Write-Host 'Firewall rule: allow Azure services'
    Invoke-AzJson @('sql', 'server', 'firewall-rule', 'create', '--resource-group', $ResourceGroup, '--server', $ServerName,
        '--name', 'AllowAllWindowsAzureIps', '--start-ip-address', '0.0.0.0', '--end-ip-address', '0.0.0.0') | Out-Null
}

# The database is created empty (no sample data); the pipeline applies the EF Core migrations.
az sql db show --resource-group $ResourceGroup --server $ServerName --name $DatabaseName --only-show-errors -o none 2>$null
if ($LASTEXITCODE -eq 0) {
    Write-Host "Database $DatabaseName already exists"
    $appliedTier = 'existing'
}
else {
    $baseArgs = @('sql', 'db', 'create', '--resource-group', $ResourceGroup, '--server', $ServerName, '--name', $DatabaseName)
    $appliedTier = $null

    if ($Tier -in 'Auto', 'Free') {
        Write-Host "Creating empty database $DatabaseName using the free offer"
        & az @baseArgs --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless `
            --use-free-limit --free-limit-exhaustion-behavior AutoPause --backup-storage-redundancy Local `
            --only-show-errors -o none
        if ($LASTEXITCODE -eq 0) { $appliedTier = 'Free offer (serverless, pauses when the free allowance is used)' }
        elseif ($Tier -eq 'Free') { throw 'The free offer is not available for this subscription, region or cloud.' }
        else { Write-Warning 'The free offer is not available here; falling back to the Basic tier.' }
    }

    if (-not $appliedTier) {
        Write-Host "Creating empty database $DatabaseName in the Basic tier"
        Invoke-AzJson ($baseArgs + @('--edition', 'Basic')) | Out-Null
        $appliedTier = 'Basic (5 DTU, about $5 a month)'
    }
}

Write-Host ''
Write-Host "Done. Server: $($server.fullyQualifiedDomainName)  Database: $DatabaseName  Tier: $appliedTier"
Write-Host ''
Write-Host 'GitHub "production" environment variables for the deploy workflow:'
Write-Host "  SQL_SERVER_FQDN=$($server.fullyQualifiedDomainName)"
Write-Host "  SQL_DATABASE_NAME=$DatabaseName"
Write-Host ''
Write-Host 'Next:'
Write-Host '  1. Run `azd provision` once so the managed identities exist (see the quickstart for the values it needs).'
Write-Host '  2. As the Entra admin above, run infra/sql/grant-identities.sql against this database to grant the API and migration identities access.'
Write-Host '  3. Run the Deploy workflow: it applies the EF Core migrations and deploys the apps.'
if (-not $AllowAzureServices) {
    Write-Warning 'The Azure-hosted API and the GitHub runner cannot reach this server until you re-run with -AllowAzureServices (or arrange private networking).'
}

[pscustomobject]@{
    Cloud        = $cloudInfo.Name
    ResourceGroup = $ResourceGroup
    ServerName   = $ServerName
    ServerFqdn   = $server.fullyQualifiedDomainName
    DatabaseName = $DatabaseName
    Tier         = $appliedTier
}
