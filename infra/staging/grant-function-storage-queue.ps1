# Grants the func-maroon1-stg user-assigned identity queue/blob access on the *actual*
# AzureWebJobsStorage account (from app settings), then sets AZURE_CLIENT_ID.
# Requires: az login, permission to create role assignments.

param(
    [string]$ResourceGroup = 'rg-maroon1-staging',
    [string]$FunctionAppName = 'func-maroon1-stg'
)

$ErrorActionPreference = 'Stop'

$settings = az functionapp config appsettings list -g $ResourceGroup -n $FunctionAppName -o json | ConvertFrom-Json
$queueUri = ($settings | Where-Object { $_.name -eq 'AzureWebJobsStorage__queueServiceUri' }).value
$clientIdSetting = ($settings | Where-Object { $_.name -eq 'AzureWebJobsStorage__clientId' }).value
if (-not $queueUri) {
    throw "AzureWebJobsStorage__queueServiceUri is not set on '$FunctionAppName'. Cannot infer storage account."
}

# https://{account}.queue.core.windows.net
$hostPart = ([Uri]$queueUri).Host
$storageAccountName = $hostPart.Split('.')[0]
Write-Host "Jobs storage account from app settings: $storageAccountName"

$scope = az storage account show -g $ResourceGroup -n $storageAccountName --query id -o tsv
if (-not $scope) {
    $scope = az storage account show -n $storageAccountName --query id -o tsv
}
if (-not $scope) { throw "Storage account '$storageAccountName' was not found." }

$identityJson = az functionapp identity show -g $ResourceGroup -n $FunctionAppName -o json | ConvertFrom-Json
$principalId = $null
$clientId = $clientIdSetting

if ($identityJson.userAssignedIdentities) {
    $props = $identityJson.userAssignedIdentities.PSObject.Properties
    foreach ($prop in $props) {
        $entry = $prop.Value
        if ($clientId -and $entry.clientId -eq $clientId) {
            $principalId = [string]$entry.principalId
            break
        }
        if (-not $principalId) {
            $principalId = [string]$entry.principalId
            $clientId = [string]$entry.clientId
        }
    }
}
if (-not $principalId) { $principalId = [string]$identityJson.principalId }
if (-not $principalId) { throw "No managed identity principal id on '$FunctionAppName'." }

Write-Host "Principal id: $principalId"
Write-Host "Client id:    $clientId"

foreach ($role in @('Storage Queue Data Contributor', 'Storage Blob Data Contributor')) {
    $existing = az role assignment list --scope $scope --assignee-object-id $principalId --role $role --query '[0].id' -o tsv 2>$null
    if ($existing) {
        Write-Host "$role already assigned on $storageAccountName."
        continue
    }
    Write-Host "Assigning $role on $storageAccountName ..."
    az role assignment create `
        --role $role `
        --assignee-object-id $principalId `
        --assignee-principal-type ServicePrincipal `
        --scope $scope `
        -o none
}

if ($clientId) {
    Write-Host "Setting AZURE_CLIENT_ID=$clientId"
    az functionapp config appsettings set -g $ResourceGroup -n $FunctionAppName --settings "AZURE_CLIENT_ID=$clientId" -o none
}

Write-Host "Done. Wait 1-2 minutes for RBAC, then retry chat send."