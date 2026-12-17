# Start the Functions host for local web development against staging App Configuration / SQL / Storage.
# Clears managed-identity env vars so DefaultAzureCredential uses az login, not AZURE_CLIENT_ID.
# Host storage is identity-based against stmaroon1staging (no Azurite, no account keys).

$ErrorActionPreference = 'Stop'

Remove-Item Env:AZURE_CLIENT_ID, Env:AZURE_CLIENT_SECRET, Env:AZURE_CLIENT_CERTIFICATE_PATH, Env:AZURE_TENANT_ID -ErrorAction SilentlyContinue
Remove-Item Env:AzureWebJobsStorage -ErrorAction SilentlyContinue

az account show --output none
if ($LASTEXITCODE -ne 0) {
    az login
    if ($LASTEXITCODE -ne 0) {
        throw 'az login failed.'
    }
}

$env:FUNCTIONS_WORKER_RUNTIME = 'dotnet-isolated'
$env:AzureWebJobsStorage__blobServiceUri = 'https://stmaroon1staging.blob.core.windows.net'
$env:AzureWebJobsStorage__queueServiceUri = 'https://stmaroon1staging.queue.core.windows.net'
$env:AzureWebJobsStorage__tableServiceUri = 'https://stmaroon1staging.table.core.windows.net'

func start --cors http://localhost:3000,http://localhost:5173,http://127.0.0.1:3000,http://127.0.0.1:5173
