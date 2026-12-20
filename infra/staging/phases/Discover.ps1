# Phase discover: login, inventory the group, select one resource per type, choose a region.

function Assert-AzureSession {
    $result = Invoke-AzCli -Arguments @('account', 'show', '-o', 'json') -ExpectJson -AllowFailure
    if ($result.ExitCode -ne 0) {
        throw "Azure CLI is not logged in. Run 'az login', then re-run infra/staging/run.ps1."
    }
    $account = $result.Json
    $script:Inventory.subscriptionId = [string](Get-DictionaryValue $account 'id')
    $script:Inventory.subscriptionName = [string](Get-DictionaryValue $account 'name')
    $script:Inventory.tenantId = [string](Get-DictionaryValue $account 'tenantId')
    $user = Get-DictionaryValue $account 'user'
    $script:Inventory.signedInUser = [ordered]@{
        name     = [string](Get-DictionaryValue $user 'name')
        objectId = $script:Inventory.signedInUser.objectId
        type     = [string](Get-DictionaryValue $user 'type')
    }
    $signedIn = Resolve-SignedInObjectId
    if ($signedIn) { $script:Inventory.signedInUser.objectId = $signedIn }
}

function Resolve-SignedInObjectId {
    $user = $script:Inventory.signedInUser
    $direct = Invoke-AzCli -Arguments @('ad', 'signed-in-user', 'show', '--query', 'id', '-o', 'tsv') -AllowFailure
    if ($direct.ExitCode -eq 0 -and $direct.Text) { return $direct.Text.Trim() }
    if ($user.type -eq 'user' -and $user.name) {
        $byName = Invoke-AzCli -Arguments @('ad', 'user', 'show', '--id', $user.name, '--query', 'id', '-o', 'tsv') -AllowFailure
        if ($byName.ExitCode -eq 0 -and $byName.Text) { return $byName.Text.Trim() }
    }
    if ($user.type -eq 'servicePrincipal' -and $user.name) {
        $byApp = Invoke-AzCli -Arguments @('ad', 'sp', 'show', '--id', $user.name, '--query', 'id', '-o', 'tsv') -AllowFailure
        if ($byApp.ExitCode -eq 0 -and $byApp.Text) { return $byApp.Text.Trim() }
    }
    Write-Host "Could not resolve the signed-in object id ($($direct.Text)). Role assignment will use the sign-in name when it can."
    return $null
}

function Assert-ResourceGroup {
    $result = Invoke-AzCli -Arguments @('group', 'exists', '-n', $script:ResourceGroup, '-o', 'tsv')
    if ($result.Text.Trim().ToLowerInvariant() -ne 'true') {
        throw "Resource group '$($script:ResourceGroup)' was not found in subscription '$($script:Inventory.subscriptionName)'. This script does not create the group."
    }
}

function Set-SelectedRegion {
    $result = Invoke-AzCli -Arguments @(
        'account', 'list-locations',
        '--query', "[?metadata.regionType=='Physical'].name",
        '-o', 'json'
    ) -ExpectJson
    $available = New-Object System.Collections.Generic.List[string]
    foreach ($name in (ConvertTo-ObjectArray $result.Json)) {
        $normalized = ConvertTo-LocationName ([string]$name)
        if ($normalized) { $available.Add($normalized) }
    }
    $selected = New-Object System.Collections.Generic.List[string]
    foreach ($region in $script:PreferredRegions) {
        if ($available -contains $region) { $selected.Add($region) }
    }
    if ($selected.Count -eq 0) {
        throw 'None of eastus, eastus2, or southcentralus are available in this subscription.'
    }
    $script:Inventory.availableRegions = $selected
    $script:Inventory.selectedRegionForNewResources = [string]$selected[0]
}

function Get-Candidates {
    param(
        $All,
        [string[]]$Types,
        [ValidateSet('any', 'web', 'function')]
        [string]$Workload = 'any'
    )
    $list = New-Object System.Collections.Generic.List[object]
    foreach ($item in (ConvertTo-ObjectArray $All)) {
        if ($Types -notcontains $item.type) { continue }
        $kind = [string]$item.kind
        if ($Workload -eq 'web' -and (Test-IsFunctionAppKind $kind)) { continue }
        if ($Workload -eq 'function' -and -not (Test-IsFunctionAppKind $kind)) { continue }
        $list.Add((ConvertTo-ListItem $item))
    }
    return ,$list
}

function Get-SqlDatabaseName {
    param($Item)
    $id = [string]$Item.id
    $marker = '/databases/'
    $index = $id.LastIndexOf($marker)
    if ($index -ge 0) { return $id.Substring($index + $marker.Length) }
    $raw = [string]$Item.name
    if ($raw.Contains('/')) { return ($raw -split '/')[-1] }
    return $raw
}

function Select-SqlDatabase {
    param($All, $ServerRecord)
    $databases = New-Object System.Collections.Generic.List[object]
    foreach ($item in (Get-Candidates -All $All -Types $script:ResourceTypes.sqlDatabase)) {
        $databaseName = Get-SqlDatabaseName $item
        if ($databaseName -and -not [string]::Equals($databaseName, 'master', [StringComparison]::OrdinalIgnoreCase)) {
            $item.name = $databaseName
            $databases.Add($item)
        }
    }
    $none = New-Object System.Collections.Generic.List[object]
    if (-not $ServerRecord -or $ServerRecord.status -ne 'selected' -or -not $ServerRecord.id) {
        return @{ selected = $null; others = $databases; ambiguous = $false }
    }
    $owned = New-Object System.Collections.Generic.List[object]
    foreach ($item in $databases) {
        if ($item.id -and $item.id.StartsWith($ServerRecord.id + '/')) { $owned.Add($item) }
    }
    $maroon = New-Object System.Collections.Generic.List[object]
    foreach ($item in $owned) {
        if ([string]::Equals([string]$item.name, 'maroon1', [StringComparison]::OrdinalIgnoreCase)) { $maroon.Add($item) }
    }
    if ($maroon.Count -ge 1) {
        $picked = Select-StagingResource $maroon
        $others = New-Object System.Collections.Generic.List[object]
        foreach ($item in $owned) {
            if ($item.id -ne $picked.selected.id) { $others.Add($item) }
        }
        return @{ selected = $picked.selected; others = $others; ambiguous = $false }
    }
    if ($owned.Count -eq 1) {
        return @{ selected = $owned[0]; others = $none; ambiguous = $false }
    }
    if ($owned.Count -eq 0) {
        return @{ selected = $null; others = $none; ambiguous = $false }
    }
    return @{ selected = $null; others = $owned; ambiguous = $true }
}

function New-SelectedRecord {
    param([string]$Type, $Item, $Previous)
    $record = [ordered]@{
        type     = $Type
        status   = 'selected'
        origin   = $null
        name     = $Item.name
        id       = $Item.id
        location = ConvertTo-LocationName $Item.location
        kind     = $Item.kind
    }
    return (Merge-ResourceOrigin -Previous $Previous -Record $record)
}

function Get-UserAssignedIdentityRecords {
    param($UserAssignedIdentities)
    $records = New-Object System.Collections.Generic.List[object]
    if ($null -eq $UserAssignedIdentities) { return $records }
    $keys = @()
    if ($UserAssignedIdentities -is [System.Collections.IDictionary]) {
        $keys = @($UserAssignedIdentities.Keys)
    }
    else {
        $keys = @($UserAssignedIdentities.PSObject.Properties.Name)
    }
    foreach ($key in $keys) {
        $entry = Get-DictionaryValue $UserAssignedIdentities ([string]$key)
        $leaf = [string]$key
        if ($leaf.Contains('/')) { $leaf = ($leaf -split '/')[-1] }
        $records.Add([ordered]@{
            name        = $leaf
            id          = [string]$key
            clientId    = [string](Get-DictionaryValue $entry 'clientId')
            principalId = [string](Get-DictionaryValue $entry 'principalId')
        })
    }
    return $records
}

function Add-ArmDetails {
    param($Record)
    if (-not $Record.id) { return $Record }
    try {
        $arm = Get-ArmResource $Record.id
    }
    catch {
        $Record.note = "Resource details could not be read: $($_.Exception.Message)"
        return $Record
    }
    $Record.location = ConvertTo-LocationName ([string](Get-DictionaryValue $arm 'location'))
    $kind = Get-DictionaryValue $arm 'kind'
    if ($kind) { $Record.kind = [string]$kind }
    $sku = Get-DictionaryValue $arm 'sku'
    $skuName = Get-DictionaryValue $sku 'name'
    if ($skuName) { $Record.sku = [string]$skuName }
    $props = Get-DictionaryValue $arm 'properties'
    switch ($Record.type) {
        'appConfiguration' { $Record.endpoint = [string](Get-DictionaryValue $props 'endpoint') }
        'keyVault' {
            $Record.uri = [string](Get-DictionaryValue $props 'vaultUri')
            $rbac = Get-DictionaryValue $props 'enableRbacAuthorization'
            $Record.rbacEnabled = [bool]$rbac
        }
        'sqlServer' { $Record.fqdn = [string](Get-DictionaryValue $props 'fullyQualifiedDomainName') }
        'foundry' { $Record.endpoint = [string](Get-DictionaryValue $props 'endpoint') }
        'containerRegistry' {
            $Record.loginServer = [string](Get-DictionaryValue $props 'loginServer')
            $admin = Get-DictionaryValue $props 'adminUserEnabled'
            $Record.adminUserEnabled = [bool]$admin
            if ($Record.adminUserEnabled) {
                $Record.note = 'Admin user is enabled on this existing registry. This script did not change it.'
            }
        }
        'storageAccount' {
            $endpoints = Get-DictionaryValue $props 'primaryEndpoints'
            $Record.blobEndpoint = [string](Get-DictionaryValue $endpoints 'blob')
        }
        'appServicePlan' {
            $reserved = Get-DictionaryValue $props 'reserved'
            if ($null -ne $reserved) { $Record.linux = [bool]$reserved }
        }
        'webApp' {
            $Record.hostname = [string](Get-DictionaryValue $props 'defaultHostName')
            $identity = Get-DictionaryValue $arm 'identity'
            $principal = Get-DictionaryValue $identity 'principalId'
            if ($principal) { $Record.principalId = [string]$principal }
        }
        'functionApp' {
            $hostName = [string](Get-DictionaryValue $props 'defaultHostName')
            $Record.hostname = $hostName
            if ($hostName) { $Record.webhookUrl = "https://$hostName/api/webhook" }
            $fac = Get-DictionaryValue $props 'functionAppConfig'
            $runtime = Get-DictionaryValue $fac 'runtime'
            $runtimeName = Get-DictionaryValue $runtime 'name'
            $runtimeVersion = Get-DictionaryValue $runtime 'version'
            if ($runtimeName) { $Record.runtime = [string]$runtimeName }
            if ($runtimeVersion) { $Record.runtimeVersion = [string]$runtimeVersion }
            $identity = Get-DictionaryValue $arm 'identity'
            $identityType = Get-DictionaryValue $identity 'type'
            if ($identityType) { $Record.identityType = [string]$identityType }
            $principal = Get-DictionaryValue $identity 'principalId'
            if ($principal) { $Record.principalId = [string]$principal }
            $Record.userAssignedIdentities = Get-UserAssignedIdentityRecords (Get-DictionaryValue $identity 'userAssignedIdentities')
        }
        'functionAppPlan' {
            $reserved = Get-DictionaryValue $props 'reserved'
            if ($null -ne $reserved) { $Record.linux = [bool]$reserved }
        }
    }
    return $Record
}

function Add-FoundryProjects {
    param($All, $Record)
    if (-not $Record -or $Record.status -ne 'selected' -or -not $Record.id) { return }
    $projects = New-Object System.Collections.Generic.List[string]
    foreach ($item in (ConvertTo-ObjectArray $All)) {
        if ($item.type -eq 'Microsoft.CognitiveServices/accounts/projects' -and $item.id -and $item.id.StartsWith($Record.id + '/')) {
            $leaf = [string]$item.name
            if ($leaf.Contains('/')) { $leaf = ($leaf -split '/')[-1] }
            $projects.Add($leaf)
        }
    }
    $Record.projects = $projects
}

function Add-WebAppImage {
    param($Record)
    if (-not $Record -or $Record.status -ne 'selected' -or -not $Record.name) { return }
    $result = Invoke-AzCli -Arguments @('webapp', 'config', 'show', '-g', $script:ResourceGroup, '-n', $Record.name, '--query', 'linuxFxVersion', '-o', 'tsv') -AllowFailure
    if ($result.ExitCode -ne 0) {
        $Record.containerImage = $null
        return
    }
    $image = $result.Text
    if ($image -like 'DOCKER|*') { $image = $image.Substring(7) }
    $Record.containerImage = $image
    $Record.placeholderImage = ($image -eq $script:PlaceholderImage)
}

function Invoke-DiscoverPhase {
    Write-Host '== Phase discover =='
    $script:Inventory = Get-StagingInventory
    Assert-AzureSession
    Assert-ResourceGroup
    try {
    Set-SelectedRegion

    $all = Get-GroupResources
    $notSelected = New-Object System.Collections.Generic.List[object]
    $gaps = New-Object System.Collections.Generic.List[object]

    foreach ($type in @('appConfiguration', 'keyVault', 'sqlServer', 'foundry', 'containerRegistry', 'storageAccount', 'functionAppPlan', 'functionApp', 'appServicePlan', 'webApp')) {
        $previous = $script:Inventory.resources[$type]
        $workload = switch ($type) {
            { $_ -in @('appServicePlan', 'webApp') } { 'web' }
            { $_ -in @('functionAppPlan', 'functionApp') } { 'function' }
            default { 'any' }
        }
        $candidates = Get-Candidates -All $all -Types $script:ResourceTypes[$type] -Workload $workload
        $choice = Select-StagingResource $candidates
        if (-not $choice.selected) {
            $missing = New-MissingRecord $type
            if ($previous.note) { $missing.note = [string]$previous.note }
            $script:Inventory.resources[$type] = $missing
            if ($script:ExpectedTypes -contains $type) {
                $gaps.Add([ordered]@{
                    type   = $type
                    reason = "No $($script:TypeLabels[$type]) resource was found in $($script:ResourceGroup). This script does not create one."
                })
            }
            continue
        }
        $record = New-SelectedRecord -Type $type -Item $choice.selected -Previous $previous
        $record = Add-ArmDetails $record
        if ($type -eq 'foundry') { Add-FoundryProjects -All $all -Record $record }
        if ($type -eq 'webApp') { Add-WebAppImage $record }
        $script:Inventory.resources[$type] = $record
        Save-StagingInventory
        foreach ($other in (ConvertTo-ObjectArray $choice.others)) {
            $notSelected.Add([ordered]@{
                type     = $type
                name     = $other.name
                id       = $other.id
                location = $other.location
                reason   = "Another $($script:TypeLabels[$type]) was selected ($($record.name))."
            })
        }
    }

    $previousDb = $script:Inventory.resources.sqlDatabase
    $dbChoice = Select-SqlDatabase -All $all -ServerRecord $script:Inventory.resources.sqlServer
    if ($dbChoice.selected) {
        $dbRecord = New-SelectedRecord -Type 'sqlDatabase' -Item $dbChoice.selected -Previous $previousDb
        $script:Inventory.resources.sqlDatabase = Add-ArmDetails $dbRecord
        foreach ($other in (ConvertTo-ObjectArray $dbChoice.others)) {
            $notSelected.Add([ordered]@{
                type     = 'sqlDatabase'
                name     = $other.name
                id       = $other.id
                location = $other.location
                reason   = "Another Azure SQL database was selected ($($dbRecord.name))."
            })
        }
    }
    else {
        $script:Inventory.resources.sqlDatabase = New-MissingRecord 'sqlDatabase'
        $reason = if ($dbChoice.ambiguous) {
            "Multiple user databases exist on '$($script:Inventory.resources.sqlServer.name)' and none is named maroon1. No database was selected or created."
        }
        elseif ($script:Inventory.resources.sqlServer.status -ne 'selected') {
            'No Azure SQL server was found, so no database was selected. This script does not create one.'
        }
        else {
            "No user database was found on '$($script:Inventory.resources.sqlServer.name)'. This script does not create one."
        }
        $gaps.Add([ordered]@{ type = 'sqlDatabase'; reason = $reason })
        foreach ($other in (ConvertTo-ObjectArray $dbChoice.others)) {
            $notSelected.Add([ordered]@{
                type     = 'sqlDatabase'
                name     = $other.name
                id       = $other.id
                location = $other.location
                reason   = $reason
            })
        }
    }

    $script:Inventory.notSelected = $notSelected
    $script:Inventory.gaps = $gaps
    }
    finally {
        Complete-Phase 'discover'
    }
}
