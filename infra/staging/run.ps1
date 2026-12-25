# Provision or reuse the staging resources in rg-maroon1-staging.
# Each phase can be repeated. A later phase refreshes discovery first so names stay current.
#
#   ./infra/staging/run.ps1 -Phase discover
#   ./infra/staging/run.ps1 -Phase registry
#   ./infra/staging/run.ps1 -FromPhase appservice
#
# Phases: discover, registry, storage, appservice, roles, settings

[CmdletBinding(DefaultParameterSetName = 'Phase')]
param(
    [Parameter(ParameterSetName = 'Phase', Mandatory = $true)]
    [ValidateSet('discover', 'registry', 'storage', 'appservice', 'roles', 'settings')]
    [string]$Phase,

    [Parameter(ParameterSetName = 'From', Mandatory = $true)]
    [ValidateSet('discover', 'registry', 'storage', 'appservice', 'roles', 'settings')]
    [string]$FromPhase
)

$ErrorActionPreference = 'Stop'
$env:AZURE_CORE_NO_COLOR = 'true'
$env:AZURE_CORE_ONLY_SHOW_ERRORS = 'true'
$env:AZURE_EXTENSION_USE_DYNAMIC_INSTALL = 'yes_without_prompt'

. "$PSScriptRoot\lib\Common.ps1"
. "$PSScriptRoot\lib\FunctionJobsStorage.ps1"
. "$PSScriptRoot\phases\Discover.ps1"
. "$PSScriptRoot\phases\Registry.ps1"
. "$PSScriptRoot\phases\Storage.ps1"
. "$PSScriptRoot\phases\AppService.ps1"
. "$PSScriptRoot\phases\Roles.ps1"
. "$PSScriptRoot\phases\Settings.ps1"

$order = @('discover', 'registry', 'storage', 'appservice', 'roles', 'settings')
$start = if ($PSCmdlet.ParameterSetName -eq 'From') { $FromPhase } else { $Phase }
$startIndex = [array]::IndexOf($order, $start)
if ($startIndex -lt 0) { throw "Unknown phase '$start'." }

$selected = if ($PSCmdlet.ParameterSetName -eq 'From') {
    @($order[$startIndex..($order.Length - 1)])
}
else {
    @($Phase)
}

$run = New-Object System.Collections.Generic.List[string]
if ($selected[0] -ne 'discover') { $run.Add('discover') }
foreach ($name in $selected) { $run.Add($name) }

try {
    foreach ($name in $run) {
        switch ($name) {
            'discover' { Invoke-DiscoverPhase }
            'registry' { Invoke-RegistryPhase }
            'storage' { Invoke-StoragePhase }
            'appservice' { Invoke-AppServicePhase }
            'roles' { Invoke-RolesPhase }
            'settings' { Invoke-SettingsPhase }
            default { throw "Unknown phase '$name'." }
        }
    }
}
catch {
    Write-Host ''
    Write-Host "Phase failed: $($_.Exception.Message)"
    if ($_.ScriptStackTrace) { Write-Host $_.ScriptStackTrace }
    exit 1
}

exit 0
