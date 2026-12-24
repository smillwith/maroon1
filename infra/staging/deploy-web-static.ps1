# Build the TanStack Start SPA and upload it to the staging static website.
# Requires Azure CLI login with Storage Blob Data Contributor on the account.
#
#   ./infra/staging/deploy-web-static.ps1

[CmdletBinding()]
param(
    [string]$StorageAccount = 'stmaroon1web',
    [string]$ResourceGroup = 'rg-maroon1-staging',
    [string]$FunctionsBaseUrl = 'https://func-maroon1-stg-hwgrdqgddxh5f0b9.eastus-01.azurewebsites.net',
    [ValidateSet('login', 'key')]
    [string]$AuthMode = 'login'
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$webRoot = Join-Path $repoRoot 'web'
$clientDist = Join-Path $webRoot 'dist\client'

Push-Location $webRoot
try {
    $env:VITE_FUNCTIONS_BASE_URL = $FunctionsBaseUrl
    npm run build
    if ($LASTEXITCODE -ne 0) { throw "Web build failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

if (-not (Test-Path -LiteralPath (Join-Path $clientDist 'index.html'))) {
    throw "SPA build did not produce $clientDist\index.html."
}

az storage blob upload-batch `
    --account-name $StorageAccount `
    --destination '$web' `
    --source $clientDist `
    --auth-mode $AuthMode `
    --overwrite
if ($LASTEXITCODE -ne 0) { throw "Upload to $StorageAccount/`$web failed." }

$endpoint = az storage account show -g $ResourceGroup -n $StorageAccount --query primaryEndpoints.web -o tsv
Write-Host "Uploaded SPA to $endpoint"