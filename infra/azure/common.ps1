# Shared helpers for the IRMA Entra ID scripts. Dot-source this file; do not run it directly.

$script:CloudInfo = $null

# Switches the Azure CLI to a sovereign cloud (for example AzureUSGovernment) when it is not already active.
function Use-AzureCloud {
    param([Parameter(Mandatory)][string] $Name)

    $current = az cloud show --query name -o tsv --only-show-errors
    if ($current -ne $Name) {
        Write-Host "Switching Azure CLI cloud from $current to $Name"
        az cloud set --name $Name --only-show-errors
        if ($LASTEXITCODE -ne 0) { throw "Could not switch to cloud '$Name'." }
        $script:CloudInfo = $null
    }
}

# The Graph and sign-in hosts differ per cloud (for example graph.microsoft.us and login.microsoftonline.us).
function Get-AzureCloudInfo {
    if (-not $script:CloudInfo) {
        $cloud = az cloud show --only-show-errors | ConvertFrom-Json
        $graph = $cloud.endpoints.microsoftGraphResourceId
        if (-not $graph) { $graph = 'https://graph.microsoft.com/' }
        $script:CloudInfo = [pscustomobject]@{
            Name          = $cloud.name
            GraphUri      = $graph.TrimEnd('/')
            AuthorityHost = $cloud.endpoints.activeDirectory.TrimEnd('/')
        }
    }
    return $script:CloudInfo
}

function Assert-AzureCli {
    if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
        throw 'Azure CLI (az) is not installed. See https://learn.microsoft.com/cli/azure/install-azure-cli'
    }
    $account = az account show --only-show-errors 2>$null | ConvertFrom-Json
    if (-not $account) {
        $cloudName = az cloud show --query name -o tsv --only-show-errors
        throw "Not signed in to the Azure CLI cloud '$cloudName'. For Azure Government run 'az cloud set --name AzureUSGovernment' first, then 'az login' (add --tenant <tenant-id> to pick a tenant)."
    }
    return $account
}

# Calls Microsoft Graph through the signed-in Azure CLI session and returns the parsed JSON (or nothing).
function Invoke-Graph {
    param(
        [Parameter(Mandatory)][ValidateSet('GET', 'POST', 'PATCH', 'DELETE')][string] $Method,
        [Parameter(Mandatory)][string] $Path,
        $Body
    )

    $graphUri = (Get-AzureCloudInfo).GraphUri
    $azArgs = @('rest', '--method', $Method, '--uri', "$graphUri/v1.0$Path", '--resource', $graphUri, '--only-show-errors')
    $tempFile = $null
    if ($null -ne $Body) {
        $tempFile = New-TemporaryFile
        $Body | ConvertTo-Json -Depth 10 | Set-Content -Path $tempFile -Encoding utf8
        $azArgs += @('--headers', 'Content-Type=application/json', '--body', "@$($tempFile.FullName)")
    }

    try {
        $output = & az @azArgs
        if ($LASTEXITCODE -ne 0) { throw "Microsoft Graph $Method $Path failed." }
    }
    finally {
        if ($tempFile) { Remove-Item $tempFile -Force -ErrorAction SilentlyContinue }
    }

    $text = ($output -join "`n").Trim()
    if ($text) { return $text | ConvertFrom-Json }
}

function Find-Application {
    param([Parameter(Mandatory)][string] $DisplayName)

    $filter = [uri]::EscapeDataString("displayName eq '$DisplayName'")
    $response = Invoke-Graph GET "/applications?`$filter=$filter"
    $found = @($response.value | Where-Object { $_ })
    if ($found.Count -gt 1) {
        throw "More than one application is named '$DisplayName'. Remove the duplicates or use a different name."
    }
    return $found | Select-Object -First 1
}

function Find-ServicePrincipal {
    param([Parameter(Mandatory)][string] $AppId)

    $filter = [uri]::EscapeDataString("appId eq '$AppId'")
    $response = Invoke-Graph GET "/servicePrincipals?`$filter=$filter"
    return @($response.value | Where-Object { $_ }) | Select-Object -First 1
}
