# Phase settings: non-secret web app settings, the staging doc pointer, and the local endpoint.

function Update-ArchitecturePointer {
    $path = Join-Path $script:RepoRoot 'docs\ARCHITECTURE.md'
    $text = [System.IO.File]::ReadAllText($path)
    if ($text.Contains('environments/staging.md')) {
        Write-Host 'docs/ARCHITECTURE.md already points at the staging inventory.'
        return
    }
    $needle = 'Environment-specific workflow jobs (dev/staging/prod), Azure OIDC, and ACR login will be added when subscription and naming are finalized.'
    if (-not $text.Contains($needle)) {
        throw 'Could not find the deployment paragraph in docs/ARCHITECTURE.md.'
    }
    $newline = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $addition = $newline + $newline + 'Staging resource names, locations, and role-assignment status are listed in [environments/staging.md](environments/staging.md). `infra/staging/run.ps1` regenerates that page from the live resource group.'
    $updated = $text.Replace($needle, $needle + $addition)
    [System.IO.File]::WriteAllText($path, $updated)
    Write-Host 'Added the staging inventory pointer to docs/ARCHITECTURE.md.'
}

function Update-DevelopEndpoint {
    $endpoint = [string](Get-DictionaryValue $script:Inventory.resources.appConfiguration 'endpoint')
    $path = Join-Path $script:RepoRoot 'api\appsettings.develop.json'
    if (-not $endpoint) {
        Write-Host 'App Configuration endpoint is unknown. api/appsettings.develop.json was left unchanged.'
        return
    }
    if (-not (Test-Path -LiteralPath $path)) {
        Write-Host 'api/appsettings.develop.json was not found. It was not created.'
        return
    }
    $text = [System.IO.File]::ReadAllText($path)
    if ($text -notmatch '"Endpoint"\s*:\s*""') {
        Write-Host 'api/appsettings.develop.json already has an App Configuration endpoint. It was left unchanged.'
        return
    }
    $replacement = '"Endpoint": "' + $endpoint.Replace('\', '\\').Replace('"', '\"') + '"'
    $updated = [regex]::Replace($text, '"Endpoint"\s*:\s*""', [System.Text.RegularExpressions.MatchEvaluator]{ param($match) $replacement }, 1)
    [System.IO.File]::WriteAllText($path, $updated)
    Write-Host "Set AzureAppConfiguration:Endpoint in api/appsettings.develop.json."
}

function Invoke-SettingsPhase {
    Write-Host '== Phase settings =='
    try {
        $web = $script:Inventory.resources.webApp
        if ($web.status -ne 'selected' -or -not $web.name) {
            $script:Inventory.appSettings = [ordered]@{}
            $script:Inventory.appSettingsNote = 'Not applied. No web app exists yet. Re-run -Phase settings after the App Service plan and web app are created.'
            Save-StagingInventory
            Write-Host $script:Inventory.appSettingsNote
            Update-DevelopEndpoint
            Update-ArchitecturePointer
            return
        }
        $script:Inventory.appSettingsNote = $null
        $endpoint = [string](Get-DictionaryValue $script:Inventory.resources.appConfiguration 'endpoint')
        $pairs = @('WEBSITES_PORT=8080', 'ASPNETCORE_ENVIRONMENT=Staging')
        $applied = [ordered]@{
            WEBSITES_PORT          = '8080'
            ASPNETCORE_ENVIRONMENT = 'Staging'
        }
        if ($endpoint) {
            $pairs += "AzureAppConfiguration__Endpoint=$endpoint"
            $applied['AzureAppConfiguration__Endpoint'] = $endpoint
        }
        else {
            Write-Host 'App Configuration endpoint is missing. The other non-secret settings will still be set.'
        }
        Invoke-AzCli -Arguments (@(
            'webapp', 'config', 'appsettings', 'set',
            '-g', $script:ResourceGroup,
            '-n', $web.name,
            '--settings'
        ) + $pairs) | Out-Null
        $script:Inventory.appSettings = $applied
        Save-StagingInventory
        Update-DevelopEndpoint
        Update-ArchitecturePointer
    }
    finally {
        Complete-Phase 'settings'
    }
}
