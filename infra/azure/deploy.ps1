<#
.SYNOPSIS
    Provisions, migrates, and deploys IRMA to Azure from your machine.

.DESCRIPTION
    Runs the same steps the GitHub deploy pipeline would: azd provision, apply the EF Core migration
    bundle, then azd deploy. It uses your own sign-in, so no GitHub OIDC identity is needed and it works
    the same in Azure commercial and Azure Government.

    Prerequisites:
    - Azure CLI, Azure Developer CLI (azd), and the .NET SDK installed.
    - Signed in to the target cloud: `az login` and `azd auth login` (for Azure Government run
      `az cloud set --name AzureUSGovernment` first, or pass -Cloud).
    - An azd environment with the values listed in the README (`azd env new`, then `azd env set ...`).
    - You are the Microsoft Entra administrator of the SQL server (or have schema-change rights),
      because the migration bundle runs as you.
    - The SQL server firewall allows your machine.

    Tests are not run here; they run in CI.

.PARAMETER Cloud
    Azure cloud to target. Defaults to the cloud the Azure CLI is already using.

.PARAMETER EnvironmentName
    azd environment to use. Defaults to the currently selected one.

.PARAMETER SkipProvision
    Skips `azd provision` (infrastructure is unchanged).

.EXAMPLE
    ./deploy.ps1 -Cloud AzureUSGovernment -EnvironmentName irma-prod
#>
#Requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('AzureCloud', 'AzureUSGovernment', 'AzureChinaCloud')][string] $Cloud,
    [string] $EnvironmentName,
    [switch] $SkipProvision
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

function Invoke-Native {
    param([Parameter(Mandatory)][string] $Command, [string[]] $Arguments = @())

    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command $($Arguments -join ' ') failed with exit code $LASTEXITCODE." }
}

# Parses `azd env get-values` output (KEY="value" lines).
function Get-AzdValues {
    $values = @{}
    foreach ($line in (azd env get-values)) {
        if ($line -match '^(?<k>[^=\s]+)="?(?<v>.*?)"?$') { $values[$Matches.k] = $Matches.v }
    }
    return $values
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')

if ($Cloud) { Use-AzureCloud $Cloud }
$null = Assert-AzureCli
$cloudName = (Get-AzureCloudInfo).Name
Invoke-Native azd @('config', 'set', 'cloud.name', $cloudName)
Write-Host "Cloud: $cloudName"

Push-Location $repoRoot
try {
    if ($EnvironmentName) { Invoke-Native azd @('env', 'select', $EnvironmentName) }

    if (-not $SkipProvision) {
        Invoke-Native azd @('provision', '--no-prompt')
    }

    $values = Get-AzdValues
    $sqlServer = $values['SQL_SERVER_FQDN']
    $sqlDatabase = if ($values['SQL_DATABASE_NAME']) { $values['SQL_DATABASE_NAME'] } else { 'irma' }
    if (-not $sqlServer) { throw 'SQL_SERVER_FQDN is not set in the azd environment. Run: azd env set SQL_SERVER_FQDN <server>.database.windows.net' }

    # Migrations run before the new API version is deployed.
    $bundleDir = Join-Path ([IO.Path]::GetTempPath()) "irma-efbundle-$([guid]::NewGuid().ToString('N'))"
    $runtime = if ($IsWindows) { 'win-x64' } elseif ($IsMacOS) { 'osx-x64' } else { 'linux-x64' }
    $bundle = Join-Path $bundleDir ($IsWindows ? 'efbundle.exe' : 'efbundle')
    try {
        Invoke-Native dotnet @('tool', 'restore')
        Invoke-Native dotnet @('ef', 'migrations', 'bundle', '--project', 'src/Irma.Api', '--self-contained', '-r', $runtime, '--output', $bundle, '--force')
        Invoke-Native $bundle @('--connection', "Server=tcp:$sqlServer,1433;Database=$sqlDatabase;Authentication=Active Directory Default;Encrypt=True")
    }
    finally {
        Remove-Item $bundleDir -Recurse -Force -ErrorAction SilentlyContinue
    }

    Invoke-Native azd @('deploy', '--no-prompt')

    $webUri = (Get-AzdValues)['WEB_URI']
    if ($webUri) { Write-Host "Deployed: $webUri" }
}
finally {
    Pop-Location
}
