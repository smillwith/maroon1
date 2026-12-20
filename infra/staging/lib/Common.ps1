# Shared helpers for infra/staging/run.ps1.
# Inventory is the record of real resource names. It must not contain secrets.

$script:ResourceGroup = 'rg-maroon1-staging'
$script:PreferredRegions = @('eastus', 'eastus2', 'southcentralus')
$script:PlaceholderImage = 'mcr.microsoft.com/appsvc/staticsite:latest'
$script:StagingRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script:RepoRoot = (Resolve-Path (Join-Path $script:StagingRoot '..\..')).Path
$script:InventoryPath = Join-Path $script:StagingRoot 'inventory.json'
$script:StagingDocPath = Join-Path $script:RepoRoot 'docs\environments\staging.md'

$script:ResourceTypes = [ordered]@{
    appConfiguration  = @('Microsoft.AppConfiguration/configurationStores')
    keyVault          = @('Microsoft.KeyVault/vaults')
    sqlServer         = @('Microsoft.Sql/servers')
    sqlDatabase       = @('Microsoft.Sql/servers/databases')
    foundry           = @('Microsoft.CognitiveServices/accounts', 'Microsoft.MachineLearningServices/workspaces')
    containerRegistry = @('Microsoft.ContainerRegistry/registries')
    storageAccount    = @('Microsoft.Storage/storageAccounts')
    appServicePlan    = @('Microsoft.Web/serverfarms')
    webApp            = @('Microsoft.Web/sites')
    functionAppPlan   = @('Microsoft.Web/serverfarms')
    functionApp       = @('Microsoft.Web/sites')
}

$script:TypeLabels = @{
    appConfiguration  = 'App Configuration'
    keyVault          = 'Key Vault'
    sqlServer         = 'Azure SQL server'
    sqlDatabase       = 'Azure SQL database'
    foundry           = 'Microsoft Foundry'
    containerRegistry = 'Container Registry'
    storageAccount    = 'Storage account'
    appServicePlan    = 'App Service plan'
    webApp            = 'Web App'
    functionAppPlan   = 'Function app plan'
    functionApp       = 'Function app'
}

# Used only when that type is missing from the group. The second name is the one alternate.
$script:CreateNames = @{
    containerRegistry = @('maroon1stagingacr', 'maroon1stgacr')
    storageAccount    = @('stmaroon1staging', 'stmaroon1stg')
    appServicePlan    = @('asp-maroon1-staging', 'asp-maroon1-stg')
    webApp            = @('app-maroon1-staging', 'app-maroon1-api-staging')
}

$script:ExpectedTypes = @('appConfiguration', 'keyVault', 'sqlServer', 'sqlDatabase', 'foundry', 'functionApp', 'functionAppPlan')

function Test-IsFunctionAppKind {
    param([string]$Kind)
    return ($Kind -match '(?i)functionapp')
}

function ConvertTo-LocationName {
    param([string]$Location)
    if ([string]::IsNullOrWhiteSpace($Location)) { return $null }
    $key = $Location.ToLowerInvariant().Trim()
    switch ($key) {
        'east us' { return 'eastus' }
        'east us 2' { return 'eastus2' }
        'south central us' { return 'southcentralus' }
        default { return ($key -replace '\s', '') }
    }
}

function ConvertTo-JsonString {
    param([string]$Value)
    if ($null -eq $Value) { return '""' }
    $escaped = $Value.Replace('\', '\\').Replace('"', '\"').Replace("`r", '\r').Replace("`n", '\n').Replace("`t", '\t')
    return '"' + $escaped + '"'
}

function ConvertTo-JsonText {
    param($Value, [int]$Indent = 0)
    $pad = ' ' * ($Indent * 2)
    $inner = ' ' * (($Indent + 1) * 2)
    if ($null -eq $Value) { return 'null' }
    if ($Value -is [string]) { return (ConvertTo-JsonString $Value) }
    if ($Value -is [bool]) { if ($Value) { return 'true' } else { return 'false' } }
    if ($Value -is [byte] -or $Value -is [int16] -or $Value -is [int32] -or $Value -is [int64] -or $Value -is [decimal] -or $Value -is [double] -or $Value -is [single]) {
        return [System.Convert]::ToString($Value, [System.Globalization.CultureInfo]::InvariantCulture)
    }
    if ($Value -is [System.Collections.IDictionary]) {
        $keys = New-Object System.Collections.Generic.List[object]
        foreach ($key in $Value.Keys) { $keys.Add($key) }
        if ($keys.Count -eq 0) { return '{}' }
        $lines = New-Object System.Collections.Generic.List[string]
        $lines.Add('{')
        for ($i = 0; $i -lt $keys.Count; $i++) {
            $comma = if ($i -lt ($keys.Count - 1)) { ',' } else { '' }
            $rendered = ConvertTo-JsonText -Value $Value[$keys[$i]] -Indent ($Indent + 1)
            $lines.Add("$inner$(ConvertTo-JsonString ([string]$keys[$i])): $rendered$comma")
        }
        $lines.Add("$pad}")
        return ($lines -join "`n")
    }
    if ($Value -is [System.Collections.IEnumerable]) {
        $items = New-Object System.Collections.Generic.List[object]
        foreach ($item in $Value) { $items.Add($item) }
        if ($items.Count -eq 0) { return '[]' }
        $lines = New-Object System.Collections.Generic.List[string]
        $lines.Add('[')
        for ($i = 0; $i -lt $items.Count; $i++) {
            $comma = if ($i -lt ($items.Count - 1)) { ',' } else { '' }
            $rendered = ConvertTo-JsonText -Value $items[$i] -Indent ($Indent + 1)
            $lines.Add("$inner$rendered$comma")
        }
        $lines.Add("$pad]")
        return ($lines -join "`n")
    }
    if ($Value -is [pscustomobject]) {
        $ordered = [ordered]@{}
        foreach ($property in $Value.PSObject.Properties) {
            $ordered[$property.Name] = $property.Value
        }
        return ConvertTo-JsonText -Value $ordered -Indent $Indent
    }
    return (ConvertTo-JsonString ([string]$Value))
}

function ConvertTo-DeepOrdered {
    param($Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [string] -or $Value -is [bool] -or $Value -is [ValueType]) { return $Value }
    if ($Value -is [System.Collections.IDictionary]) {
        $ordered = [ordered]@{}
        foreach ($key in @($Value.Keys)) {
            $ordered[[string]$key] = ConvertTo-DeepOrdered $Value[$key]
        }
        return $ordered
    }
    if ($Value -is [System.Collections.IEnumerable]) {
        $items = New-Object System.Collections.Generic.List[object]
        foreach ($item in $Value) { $items.Add((ConvertTo-DeepOrdered $item)) }
        return @($items.ToArray())
    }
    if ($Value -is [pscustomobject]) {
        $ordered = [ordered]@{}
        foreach ($property in $Value.PSObject.Properties) {
            $ordered[$property.Name] = ConvertTo-DeepOrdered $property.Value
        }
        return $ordered
    }
    return $Value
}

function New-MissingRecord {
    param([string]$Type)
    [ordered]@{
        type     = $Type
        status   = 'missing'
        origin   = $null
        name     = $null
        id       = $null
        location = $null
    }
}

function New-StagingInventory {
    $resources = [ordered]@{}
    foreach ($type in $script:ResourceTypes.Keys) {
        $resources[$type] = New-MissingRecord $type
    }
    [ordered]@{
        subscriptionId                   = $null
        subscriptionName                 = $null
        tenantId                         = $null
        signedInUser                     = [ordered]@{ name = $null; objectId = $null; type = $null }
        resourceGroup                    = $script:ResourceGroup
        preferredRegionOrder             = @($script:PreferredRegions)
        availableRegions                 = @()
        selectedRegionForNewResources    = $null
        regionMismatches                 = @()
        gaps                             = @()
        notSelected                      = @()
        resources                        = $resources
        roleAssignments                  = @()
        appSettings                      = [ordered]@{}
        sqlEntraAdmin                    = [ordered]@{ set = $null; login = $null; detail = $null }
        webAppAcrUseManagedIdentityCreds = $null
        updatedAt                        = $null
        lastPhase                        = $null
    }
}

function ConvertTo-ObjectArray {
    param($Value)
    $list = New-Object System.Collections.Generic.List[object]
    if ($null -ne $Value) {
        $enumerable = $Value -is [System.Collections.IEnumerable] -and $Value -isnot [string] -and $Value -isnot [System.Collections.IDictionary]
        if ($enumerable) {
            foreach ($item in $Value) {
                if ($null -ne $item) { $list.Add($item) }
            }
        }
        else {
            $list.Add($Value)
        }
    }
    # The comma keeps a one-item list from being unwrapped by PowerShell.
    return ,$list
}

function Get-StagingInventory {
    if (-not (Test-Path -LiteralPath $script:InventoryPath)) {
        return (New-StagingInventory)
    }
    $text = [System.IO.File]::ReadAllText($script:InventoryPath)
    if ([string]::IsNullOrWhiteSpace($text)) { return (New-StagingInventory) }
    $parsed = ConvertTo-DeepOrdered ($text | ConvertFrom-Json)
    $fresh = New-StagingInventory
    foreach ($key in @($parsed.Keys)) {
        if ($key -eq 'resources') { continue }
        $fresh[$key] = $parsed[$key]
    }
    foreach ($type in $script:ResourceTypes.Keys) {
        if ($parsed.resources -and $parsed.resources.Contains($type) -and $parsed.resources[$type]) {
            $fresh.resources[$type] = $parsed.resources[$type]
        }
    }
    foreach ($key in @('regionMismatches', 'gaps', 'notSelected', 'roleAssignments', 'availableRegions')) {
        $fresh[$key] = ConvertTo-ObjectArray $fresh[$key]
    }
    $fresh.preferredRegionOrder = @($script:PreferredRegions)
    if (-not $fresh.signedInUser) {
        $fresh.signedInUser = [ordered]@{ name = $null; objectId = $null; type = $null }
    }
    if (-not $fresh.appSettings) { $fresh.appSettings = [ordered]@{} }
    if (-not $fresh.sqlEntraAdmin) {
        $fresh.sqlEntraAdmin = [ordered]@{ set = $null; login = $null; detail = $null }
    }
    return $fresh
}

function Save-StagingInventory {
    $script:Inventory.updatedAt = [DateTime]::UtcNow.ToString('o')
    $json = ConvertTo-JsonText $script:Inventory
    $directory = Split-Path -Parent $script:InventoryPath
    if (-not (Test-Path -LiteralPath $directory)) {
        New-Item -ItemType Directory -Path $directory | Out-Null
    }
    [System.IO.File]::WriteAllText($script:InventoryPath, $json + "`n")
}

function Invoke-AzCli {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments,
        [switch]$AllowFailure,
        [switch]$ExpectJson
    )
    if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
        throw 'Azure CLI (az) was not found on PATH.'
    }
    $all = $Arguments + @('--only-show-errors')
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $raw = & az @all 2>&1
        $code = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previous
    }
    $text = (($raw | ForEach-Object {
        if ($_ -is [System.Management.Automation.ErrorRecord]) { $_.ToString() } else { "$_" }
    } | Where-Object { $_ -and $_ -ne 'System.Management.Automation.RemoteException' }) -join "`n").Trim()
    $parsed = $null
    if ($ExpectJson -and $code -eq 0 -and $text) {
        try {
            $parsed = ConvertTo-DeepOrdered ($text | ConvertFrom-Json)
        }
        catch {
            throw "Azure CLI returned text that is not JSON for 'az $($Arguments -join ' ')': $text"
        }
    }
    if ($code -ne 0 -and -not $AllowFailure) {
        throw "az $($Arguments -join ' ') failed (${code}): $text"
    }
    [pscustomobject]@{
        ExitCode = $code
        Text     = $text
        Json     = $parsed
    }
}

function Get-ResourceScore {
    param([string]$Name, [string]$Location)
    $score = 0
    $lower = ''
    if ($Name) { $lower = $Name.ToLowerInvariant() }
    if ($lower.Contains('maroon1')) { $score += 1000 }
    if ($lower.Contains('staging') -or $lower.Contains('stg')) { $score += 100 }
    switch (ConvertTo-LocationName $Location) {
        'eastus' { $score += 30 }
        'eastus2' { $score += 20 }
        'southcentralus' { $score += 10 }
    }
    return $score
}

function Select-StagingResource {
    param($Candidates)
    $items = ConvertTo-ObjectArray $Candidates
    $others = New-Object System.Collections.Generic.List[object]
    if ($items.Count -eq 0) {
        return @{ selected = $null; others = $others }
    }
    $sorted = ConvertTo-ObjectArray ($items | Sort-Object @{
            Expression = { Get-ResourceScore $_.name $_.location }
            Descending = $true
        }, @{
            Expression = { if ($_.createdTime) { [string]$_.createdTime } else { '9999-12-31T23:59:59Z' } }
            Descending = $false
        }, @{
            Expression = { [string]$_.name }
            Descending = $false
        })
    for ($i = 1; $i -lt $sorted.Count; $i++) { $others.Add($sorted[$i]) }
    @{ selected = $sorted[0]; others = $others }
}

function ConvertTo-ListItem {
    param($Item)
    $created = $null
    if ($Item -is [System.Collections.IDictionary] -and $Item.Contains('createdTime')) {
        $created = $Item['createdTime']
    }
    elseif ($Item.PSObject.Properties.Name -contains 'createdTime') {
        $created = $Item.createdTime
    }
    [ordered]@{
        name        = [string]$Item.name
        id          = [string]$Item.id
        location    = ConvertTo-LocationName ([string]$Item.location)
        type        = [string]$Item.type
        kind        = if ($Item.kind) { [string]$Item.kind } else { $null }
        createdTime = if ($created) { [string]$created } else { $null }
    }
}

function Get-GroupResources {
    $result = Invoke-AzCli -Arguments @('resource', 'list', '-g', $script:ResourceGroup, '-o', 'json') -ExpectJson
    $list = ConvertTo-ObjectArray $result.Json
    return ,$list
}

function Get-ArmResource {
    param([string]$Id)
    $result = Invoke-AzCli -Arguments @('resource', 'show', '--ids', $Id, '-o', 'json') -ExpectJson
    return $result.Json
}

function Get-DictionaryValue {
    param($Object, [string]$Name)
    if ($null -eq $Object) { return $null }
    if ($Object -is [System.Collections.IDictionary]) {
        if ($Object.Contains($Name)) { return $Object[$Name] }
        return $null
    }
    $property = $Object.PSObject.Properties[$Name]
    if ($property) { return $property.Value }
    return $null
}

function Test-RegionError {
    param([string]$Message)
    if ([string]::IsNullOrWhiteSpace($Message)) { return $false }
    return $Message -match '(?i)LocationNotAvailable|InvalidResourceLocation|RegionNotSupported|NoRegisteredProviderFound|SkuNotAvailable|CapacityRestriction|not available|unavailable|specified location|location constraint|location is restricted|additional quota|current limit|try a different region'
}

function New-ResourceInPreferredRegion {
    param([Parameter(Mandatory = $true)][scriptblock]$Create)
    $order = New-Object System.Collections.Generic.List[string]
    $candidates = @($script:Inventory.selectedRegionForNewResources) + @($script:PreferredRegions)
    foreach ($region in $candidates) {
        if ($region -and ($script:Inventory.availableRegions -contains $region) -and -not $order.Contains($region)) {
            $order.Add($region)
        }
    }
    if ($order.Count -eq 0) {
        throw 'No preferred region (eastus, eastus2, southcentralus) is available in this subscription.'
    }
    $errors = New-Object System.Collections.Generic.List[string]
    foreach ($location in $order) {
        try {
            $created = & $Create $location
            return @{ location = $location; result = $created }
        }
        catch {
            $message = $_.Exception.Message
            $errors.Add("${location}: $message")
            if (-not (Test-RegionError $message)) { throw }
            Write-Host "Region '$location' cannot host this resource. Trying the next region."
        }
    }
    throw "Could not create the resource in any candidate region.`n$($errors -join "`n")"
}

function Test-GlobalNameAvailable {
    param([string]$Type, [string]$Name)
    switch ($Type) {
        'appServicePlan' { return $true }
        'containerRegistry' {
            $result = Invoke-AzCli -Arguments @('acr', 'check-name', '-n', $Name, '-o', 'json') -ExpectJson
            return [bool](Get-DictionaryValue $result.Json 'nameAvailable')
        }
        'storageAccount' {
            $result = Invoke-AzCli -Arguments @('storage', 'account', 'check-name', '-n', $Name, '-o', 'json') -ExpectJson
            return [bool](Get-DictionaryValue $result.Json 'nameAvailable')
        }
        'webApp' {
            $url = "https://management.azure.com/subscriptions/$($script:Inventory.subscriptionId)/providers/Microsoft.Web/checkNameAvailability?api-version=2022-09-01"
            $body = '{"name":"' + $Name + '","type":"Microsoft.Web/sites"}'
            $file = [System.IO.Path]::GetTempFileName()
            try {
                [System.IO.File]::WriteAllText($file, $body)
                $result = Invoke-AzCli -Arguments @('rest', '--method', 'post', '--url', $url, '--body', "@$file") -ExpectJson
            }
            finally {
                Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
            }
            return [bool](Get-DictionaryValue $result.Json 'nameAvailable')
        }
        default { throw "No global name check is defined for $Type." }
    }
}

function Resolve-CreateName {
    param([string]$Type)
    $names = @($script:CreateNames[$Type])
    foreach ($name in $names) {
        if (Test-GlobalNameAvailable -Type $Type -Name $name) { return $name }
        Write-Host "Name '$name' is already taken outside this resource group."
    }
    throw "Both candidate names for $($script:TypeLabels[$Type]) are taken outside '$($script:ResourceGroup)': $($names -join ', '). No resource was created."
}

function Update-RegionMismatches {
    $selected = $script:Inventory.selectedRegionForNewResources
    $mismatches = New-Object System.Collections.Generic.List[object]
    foreach ($type in $script:ResourceTypes.Keys) {
        $record = $script:Inventory.resources[$type]
        if ($record -and $record.status -eq 'selected' -and $record.location -and $selected -and ($record.location -ne $selected)) {
            $mismatches.Add([ordered]@{
                type     = $type
                name     = $record.name
                location = $record.location
                selectedRegion = $selected
            })
        }
    }
    $script:Inventory.regionMismatches = $mismatches
}

function Merge-ResourceOrigin {
    param($Previous, $Record)
    if ($Previous -and $Previous.id -and $Record.id -and ($Previous.id -eq $Record.id) -and $Previous.origin) {
        $Record.origin = $Previous.origin
    }
    elseif (-not $Record.origin) {
        $Record.origin = 'existing'
    }
    return $Record
}

function Write-InventoryTable {
    Write-Host ''
    Write-Host "Resource group: $($script:ResourceGroup)"
    Write-Host "Subscription:   $($script:Inventory.subscriptionName) ($($script:Inventory.subscriptionId))"
    Write-Host "New resources:  $($script:Inventory.selectedRegionForNewResources)"
    Write-Host ''
    $rows = foreach ($type in $script:ResourceTypes.Keys) {
        $record = $script:Inventory.resources[$type]
        [pscustomobject]@{
            Type     = $script:TypeLabels[$type]
            Status   = $record.status
            Name     = $record.name
            Location = $record.location
        }
    }
    $rows | Format-Table -AutoSize | Out-String | Write-Host
    if ($script:Inventory.regionMismatches.Count -gt 0) {
        Write-Host 'Region differences (left in place):'
        foreach ($mismatch in $script:Inventory.regionMismatches) {
            Write-Host "  $($script:TypeLabels[$mismatch.type]) '$($mismatch.name)' is in $($mismatch.location); new resources use $($mismatch.selectedRegion)."
        }
    }
}

function Format-MarkdownCell {
    param($Value)
    if ($null -eq $Value -or "$Value" -eq '') { return '' }
    return (("$Value") -replace '\|', '\|' -replace "`r|`n", ' ')
}

function Write-StagingDocument {
    $inventory = $script:Inventory
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('# Staging environment')
    $lines.Add('')
    $lines.Add('Generated by `infra/staging/run.ps1` from resource group `rg-maroon1-staging`. This page lists names, locations, and role status. It does not contain secrets.')
    $lines.Add('')
    $lines.Add('| Field | Value |')
    $lines.Add('|---|---|')
    $lines.Add("| Subscription | $(Format-MarkdownCell $inventory.subscriptionName) ($(Format-MarkdownCell $inventory.subscriptionId)) |")
    $lines.Add("| Tenant | $(Format-MarkdownCell $inventory.tenantId) |")
    $lines.Add("| Resource group | ``$($script:ResourceGroup)`` |")
    $lines.Add("| Region for new resources | ``$(Format-MarkdownCell $inventory.selectedRegionForNewResources)`` |")
    $lines.Add("| Updated (UTC) | $(Format-MarkdownCell $inventory.updatedAt) |")
    $lines.Add('')
    $lines.Add('## Selected resources')
    $lines.Add('')
    $lines.Add('One resource is selected per type. Existing resources are reused.')
    $lines.Add('')
    $lines.Add('| Type | Name | Location | Status | Details |')
    $lines.Add('|---|---|---|---|---|')
    foreach ($type in $script:ResourceTypes.Keys) {
        $record = $inventory.resources[$type]
        $details = New-Object System.Collections.Generic.List[string]
        foreach ($field in @('endpoint', 'uri', 'loginServer', 'blobEndpoint', 'fqdn', 'hostname', 'webhookUrl', 'runtime', 'runtimeVersion', 'identityType', 'sku', 'kind', 'principalId', 'containerImage', 'rbacEnabled', 'adminUserEnabled', 'origin')) {
            $value = Get-DictionaryValue $record $field
            if ($null -ne $value -and "$value" -ne '') {
                $details.Add("$field=``$value``")
            }
        }
        $projects = ConvertTo-ObjectArray (Get-DictionaryValue $record 'projects')
        if ($projects.Count -gt 0) {
            $projectNames = New-Object System.Collections.Generic.List[string]
            foreach ($project in $projects) { $projectNames.Add([string]$project) }
            $details.Add('projects=' + [string]::Join(', ', $projectNames.ToArray()))
        }
        $id = Get-DictionaryValue $record 'id'
        if ($id) { $details.Add("id=``$id``") }
        $note = Get-DictionaryValue $record 'note'
        if ($note) { $details.Add([string]$note) }
        $lines.Add("| $($script:TypeLabels[$type]) | $(Format-MarkdownCell $record.name) | $(Format-MarkdownCell $record.location) | $(Format-MarkdownCell $record.status) | $(Format-MarkdownCell ($details -join '; ')) |")
    }
    $lines.Add('')
    $lines.Add('## Region differences')
    $lines.Add('')
    $lines.Add('These resources are not in the region chosen for new resources. They were not moved.')
    $lines.Add('')
    if ((ConvertTo-ObjectArray $inventory.regionMismatches).Count -eq 0) {
        $lines.Add('None.')
    }
    else {
        $lines.Add('| Type | Name | Location | Region for new resources |')
        $lines.Add('|---|---|---|---|')
        foreach ($mismatch in $inventory.regionMismatches) {
            $lines.Add("| $($script:TypeLabels[$mismatch.type]) | $(Format-MarkdownCell $mismatch.name) | $(Format-MarkdownCell $mismatch.location) | $(Format-MarkdownCell $mismatch.selectedRegion) |")
        }
    }
    $lines.Add('')
    $lines.Add('## Not selected')
    $lines.Add('')
    $lines.Add('Other resources of the same type were left in the group. Nothing was deleted.')
    $lines.Add('')
    if ((ConvertTo-ObjectArray $inventory.notSelected).Count -eq 0) {
        $lines.Add('None.')
    }
    else {
        $lines.Add('| Type | Name | Location | Reason |')
        $lines.Add('|---|---|---|---|')
        foreach ($extra in $inventory.notSelected) {
            $lines.Add("| $($script:TypeLabels[$extra.type]) | $(Format-MarkdownCell $extra.name) | $(Format-MarkdownCell $extra.location) | $(Format-MarkdownCell $extra.reason) |")
        }
    }
    $lines.Add('')
    $lines.Add('## Gaps')
    $lines.Add('')
    $lines.Add('App Configuration, Key Vault, Azure SQL, and Microsoft Foundry are expected to already exist. This run does not create them.')
    $lines.Add('')
    if ((ConvertTo-ObjectArray $inventory.gaps).Count -eq 0) {
        $lines.Add('None.')
    }
    else {
        foreach ($gap in $inventory.gaps) {
            $lines.Add("- **$($script:TypeLabels[$gap.type])**: $(Format-MarkdownCell $gap.reason)")
        }
    }
    $lines.Add('')
    $lines.Add('## Endpoints')
    $lines.Add('')
    $appConfigEndpoint = Get-DictionaryValue $inventory.resources.appConfiguration 'endpoint'
    $vaultUri = Get-DictionaryValue $inventory.resources.keyVault 'uri'
    if ($appConfigEndpoint) { $lines.Add("- App Configuration: ``$appConfigEndpoint``") } else { $lines.Add('- App Configuration: not found') }
    if ($vaultUri) { $lines.Add("- Key Vault: ``$vaultUri``") } else { $lines.Add('- Key Vault: not found') }
    $webhookUrl = Get-DictionaryValue $inventory.resources.functionApp 'webhookUrl'
    if ($webhookUrl) { $lines.Add("- Twilio webhook (POST): ``$webhookUrl``") } else { $lines.Add('- Twilio webhook: function app not discovered') }
    $functionHost = Get-DictionaryValue $inventory.resources.functionApp 'hostname'
    if ($functionHost) {
        $lines.Add("- Foundry agent test (POST): ``https://$functionHost/api/agent/test`` — see [AGENT-FOUNDRY.md](../AGENT-FOUNDRY.md#test-endpoint-staging-function)")
    }
    $lines.Add('')
    $lines.Add('## Role assignments')
    $lines.Add('')
    $lines.Add('Roles are assigned on the individual resource. A failed row is retried the next time the roles phase runs. Blocked rows are skipped until the recorded condition changes.')
    $lines.Add('')
    $lines.Add('The Function app identities need **App Configuration Data Reader** and **Key Vault Secrets User** on the store and vault. `AZURE_CLIENT_ID` makes `DefaultAzureCredential` use the user-assigned identity, so that identity must have those data-plane roles.')
    $lines.Add('')
    if ((ConvertTo-ObjectArray $inventory.roleAssignments).Count -eq 0) {
        $lines.Add('None recorded yet.')
    }
    else {
        $lines.Add('| Assignee | Role | Scope | Status | Detail |')
        $lines.Add('|---|---|---|---|---|')
        foreach ($role in $inventory.roleAssignments) {
            $lines.Add("| $(Format-MarkdownCell $role.assignee) | $(Format-MarkdownCell $role.role) | $(Format-MarkdownCell $role.scope) | $(Format-MarkdownCell $role.status) | $(Format-MarkdownCell $role.detail) |")
        }
    }
    $lines.Add('')
    $lines.Add('## SQL Entra admin')
    $lines.Add('')
    $entra = $inventory.sqlEntraAdmin
    if ($null -eq $entra -or $null -eq (Get-DictionaryValue $entra 'set')) {
        $lines.Add('Not checked yet. The roles phase records whether an Entra administrator is set. Firewall rules, passwords, and database users are not changed.')
    }
    else {
        $setText = if (Get-DictionaryValue $entra 'set') { 'yes' } else { 'no' }
        $login = Get-DictionaryValue $entra 'login'
        $detail = Get-DictionaryValue $entra 'detail'
        $lines.Add("- Set: $setText")
        if ($login) { $lines.Add("- Login: ``$login``") }
        if ($detail) { $lines.Add("- Detail: $(Format-MarkdownCell $detail)") }
        $lines.Add('- Firewall rules, passwords, and database users are not changed.')
    }
    $lines.Add('')
    $lines.Add('## App settings')
    $lines.Add('')
    $lines.Add('Only non-secret settings are written: `WEBSITES_PORT`, `ASPNETCORE_ENVIRONMENT`, and `AzureAppConfiguration__Endpoint`.')
    $lines.Add('')
    $settingKeys = New-Object System.Collections.Generic.List[object]
    if ($inventory.appSettings) {
        foreach ($settingKey in $inventory.appSettings.Keys) { $settingKeys.Add($settingKey) }
    }
    if ($inventory.appSettingsNote) {
        $lines.Add([string]$inventory.appSettingsNote)
        $lines.Add('')
    }
    if ($settingKeys.Count -eq 0 -and -not $inventory.appSettingsNote) {
        $lines.Add('Not applied yet.')
    }
    else {
        foreach ($key in $settingKeys) {
            $lines.Add("- ``$key`` = ``$(Format-MarkdownCell $inventory.appSettings[$key])``")
        }
    }
    $lines.Add('')
    $webhookUrl = Get-DictionaryValue $inventory.resources.functionApp 'webhookUrl'
    $functionName = Get-DictionaryValue $inventory.resources.functionApp 'name'
    if ($functionName) {
        $lines.Add('### Function app (webhook + SQL)')
        $lines.Add('')
        $lines.Add("Configure on **$functionName** so the deployed worker can read App Configuration and SQL:")
        $lines.Add('')
        $lines.Add('| Setting | Purpose |')
        $lines.Add('|---------|---------|')
        $appConfigEndpoint = Get-DictionaryValue $inventory.resources.appConfiguration 'endpoint'
        if ($appConfigEndpoint) {
            $lines.Add("| ``AzureAppConfiguration__Endpoint`` | ``$appConfigEndpoint`` |")
        }
        $lines.Add('| Managed identity | System-assigned and user-assigned identities need **App Configuration Data Reader** and **Key Vault Secrets User**. `AZURE_CLIENT_ID` selects the user-assigned identity. |')
        $lines.Add('| App Configuration key | `ConnectionStrings:Maroon1` → Key Vault SQL connection string (any label, including unlabeled) |')
        $lines.Add('| App Configuration keys | `Agent:ProjectEndpoint`, `Agent:AgentName`; `Auth:JwtSigningKey`; Twilio settings |')
        $lines.Add('| Foundry access | Function identity **Foundry User** on the Foundry account |')
        $lines.Add('| SQL firewall | Allow Azure services; function outbound from Azure qualifies |')
        $lines.Add('')
        if ($webhookUrl) {
            $lines.Add('### Verify webhook SQL logging')
            $lines.Add('')
            $lines.Add('1. Ensure `ConnectionStrings:Maroon1` resolves in App Configuration.')
            $lines.Add('2. Deploy latest `develop`. The first successful start applies pending files from `db/scripts/` and records them in `dbo.SchemaScripts`.')
            $lines.Add('3. Confirm journal rows: `SELECT Name, AppliedAtUtc FROM dbo.SchemaScripts ORDER BY Name;`')
            $lines.Add("4. POST ``$webhookUrl`` with a JSON body.")
            $lines.Add('5. Expect **200** with `persisted: true`.')
            $lines.Add('')
        }
    }
    $directory = Split-Path -Parent $script:StagingDocPath
    if (-not (Test-Path -LiteralPath $directory)) {
        New-Item -ItemType Directory -Path $directory | Out-Null
    }
    [System.IO.File]::WriteAllText($script:StagingDocPath, ([string]::Join("`n", $lines.ToArray()) + "`n"))
}

function Complete-Phase {
    param([string]$Name)
    Update-RegionMismatches
    $script:Inventory.lastPhase = $Name
    Save-StagingInventory
    Write-StagingDocument
    Write-InventoryTable
}
