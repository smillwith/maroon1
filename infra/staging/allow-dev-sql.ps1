# Allow this workstation (and Azure services) to reach staging SQL over public TDS.
# Public access stays default-deny: only listed IPs can connect. Entra-only auth is left on.
#
#   ./infra/staging/allow-dev-sql.ps1
#   ./infra/staging/allow-dev-sql.ps1 -Remove
#
# Re-run when your public IPv4 changes. The workstation rule is replaced, not accumulated.

[CmdletBinding()]
param(
    [switch]$Remove
)

$ErrorActionPreference = 'Stop'

$subscriptionId = 'dc9298eb-bce3-461f-8f8c-ba01eaa74ac7'
$resourceGroup = 'rg-maroon1-staging'
$serverName = 'maroon1-stg'
$workstationRuleName = 'dev-workstation'
$azureServicesRuleName = 'AllowAllWindowsAzureIps'

function Invoke-Az {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments)
    & az @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "az $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Get-FirewallRuleJson {
    param([string]$Name)
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $json = az sql server firewall-rule show -g $resourceGroup -s $serverName -n $Name -o json 2>$null
        if ($LASTEXITCODE -eq 0 -and $json) {
            return $json
        }
        return $null
    }
    finally {
        $ErrorActionPreference = $previous
    }
}

$current = az account show --query id -o tsv
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($current)) {
    throw 'Not signed in. Run az login, then retry.'
}
if ($current.Trim() -ne $subscriptionId) {
    Invoke-Az account set --subscription $subscriptionId
}

if ($Remove) {
    if (Get-FirewallRuleJson -Name $workstationRuleName) {
        Invoke-Az sql server firewall-rule delete -g $resourceGroup -s $serverName -n $workstationRuleName
        Write-Host "Removed firewall rule $workstationRuleName."
    }
    else {
        Write-Host "Firewall rule $workstationRuleName is already absent."
    }
    return
}

Invoke-Az sql server update -g $resourceGroup -n $serverName --enable-public-network true --output none

$azureRule = Get-FirewallRuleJson -Name $azureServicesRuleName
if (-not $azureRule) {
    Invoke-Az sql server firewall-rule create `
        -g $resourceGroup `
        -s $serverName `
        -n $azureServicesRuleName `
        --start-ip-address 0.0.0.0 `
        --end-ip-address 0.0.0.0 `
        --output none
    Write-Host "Created firewall rule $azureServicesRuleName (Azure services)."
}
else {
    Write-Host "Firewall rule $azureServicesRuleName already present."
}

$publicIp = (Invoke-RestMethod -Uri 'https://api.ipify.org?format=text').Trim()
if ($publicIp -notmatch '^\d{1,3}(\.\d{1,3}){3}$') {
    throw "Could not determine a public IPv4 address (got '$publicIp')."
}

$workstation = Get-FirewallRuleJson -Name $workstationRuleName
if ($workstation) {
    Invoke-Az sql server firewall-rule update `
        -g $resourceGroup `
        -s $serverName `
        -n $workstationRuleName `
        --start-ip-address $publicIp `
        --end-ip-address $publicIp `
        --output none
    Write-Host "Updated firewall rule $workstationRuleName to $publicIp."
}
else {
    Invoke-Az sql server firewall-rule create `
        -g $resourceGroup `
        -s $serverName `
        -n $workstationRuleName `
        --start-ip-address $publicIp `
        --end-ip-address $publicIp `
        --output none
    Write-Host "Created firewall rule $workstationRuleName for $publicIp."
}
