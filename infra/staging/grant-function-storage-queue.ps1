# Applies async web chat infrastructure: jobs-storage RBAC + function app settings.
# Prefer: ./infra/staging/run.ps1 -Phase roles

param(
    [switch]$RolesOnly
)

$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\run.ps1" -Phase roles
exit $LASTEXITCODE