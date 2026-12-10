#Requires -Version 7.0
<#
.SYNOPSIS
    Deletes the IRMA app registrations created by setup-app-registrations.ps1.

.DESCRIPTION
    Removes the web registration, then the API registration, with their enterprise applications.
    All role assignments are lost. Prompts for confirmation unless -Force is given.

.EXAMPLE
    ./remove-app-registrations.ps1 -WhatIf
#>
[CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'High')]
param(
    [ValidateSet('AzureCloud', 'AzureUSGovernment', 'AzureChinaCloud')][string] $Cloud,
    [string] $ApiDisplayName = 'IRMA API',
    [string] $WebDisplayName = 'IRMA Web',
    [switch] $Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

if ($Cloud) { Use-AzureCloud $Cloud }
$account = Assert-AzureCli
Write-Host "Cloud: $((Get-AzureCloudInfo).Name)  Tenant: $($account.tenantId) ($($account.user.name))"

foreach ($displayName in @($WebDisplayName, $ApiDisplayName)) {
    $app = Find-Application $displayName
    if (-not $app) {
        Write-Host "'$displayName' not found; nothing to do."
        continue
    }

    if ($Force -or $PSCmdlet.ShouldProcess("$displayName ($($app.appId))", 'Delete app registration')) {
        $sp = Find-ServicePrincipal $app.appId
        if ($sp) { Invoke-Graph DELETE "/servicePrincipals/$($sp.id)" | Out-Null }
        Invoke-Graph DELETE "/applications/$($app.id)" | Out-Null
        Write-Host "Deleted '$displayName'."
    }
}
