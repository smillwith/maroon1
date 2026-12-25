# Function app AzureWebJobsStorage (jobs) account + async chat app settings.
# Dot-source after Common.ps1; requires $script:Inventory and Invoke-AzCli.

$script:DefaultAgentTurnQueueName = 'chat-agent-turns'

function Get-FunctionAppRecord {
    $func = $script:Inventory.resources.functionApp
    if ($func.status -ne 'selected' -or -not $func.name) { return $null }
    return $func
}

function Get-FunctionAppSettingValue {
    param([string]$FunctionAppName, [string]$SettingName)
    $result = Invoke-AzCli -Arguments @(
        'functionapp', 'config', 'appsettings', 'list',
        '-g', $script:ResourceGroup,
        '-n', $FunctionAppName,
        '-o', 'json'
    ) -ExpectJson
    foreach ($row in (ConvertTo-ObjectArray $result.Json)) {
        if ([string](Get-DictionaryValue $row 'name') -eq $SettingName) {
            return [string](Get-DictionaryValue $row 'value')
        }
    }
    return $null
}

function Update-FunctionJobsStorageInventory {
    $func = Get-FunctionAppRecord
    if (-not $func) {
        Write-Host 'No function app selected; jobs storage account was not refreshed.'
        return
    }

    $queueUri = Get-FunctionAppSettingValue -FunctionAppName $func.name -SettingName 'AzureWebJobsStorage__queueServiceUri'
    if ([string]::IsNullOrWhiteSpace($queueUri)) {
        $script:Inventory.resources.jobsStorageAccount = [ordered]@{
            type   = 'jobsStorageAccount'
            status = 'missing'
            name   = $null
            id     = $null
            note   = "Set AzureWebJobsStorage on '$($func.name)' (queue service URI) before async web chat can run."
        }
        Save-StagingInventory
        Write-Host 'AzureWebJobsStorage__queueServiceUri is not set on the function app.'
        return
    }

    $hostPart = ([Uri]$queueUri.Trim()).Host
    $accountName = $hostPart.Split('.')[0]
    $show = Invoke-AzCli -Arguments @('storage', 'account', 'show', '-g', $script:ResourceGroup, '-n', $accountName, '-o', 'json') -ExpectJson -AllowFailure
    if ($show.ExitCode -ne 0) {
        $show = Invoke-AzCli -Arguments @('storage', 'account', 'show', '-n', $accountName, '-o', 'json') -ExpectJson -AllowFailure
    }
    if ($show.ExitCode -ne 0) {
        $script:Inventory.resources.jobsStorageAccount = [ordered]@{
            type   = 'jobsStorageAccount'
            status = 'missing'
            name   = $accountName
            id     = $null
            note   = "Could not resolve storage account '$accountName' from function app settings."
        }
        Save-StagingInventory
        return
    }

    $id = [string](Get-DictionaryValue $show.Json 'id')
    $endpoints = Get-DictionaryValue $show.Json 'primaryEndpoints'
    $script:Inventory.resources.jobsStorageAccount = [ordered]@{
        type          = 'jobsStorageAccount'
        status        = 'selected'
        name          = $accountName
        id            = $id
        queueEndpoint = $queueUri.Trim()
        blobEndpoint  = [string](Get-DictionaryValue $endpoints 'blob')
        origin        = "function app '$($func.name)' AzureWebJobsStorage settings"
    }
    Save-StagingInventory
    Write-Host "Jobs storage account: $accountName (from $($func.name) settings)."
}

function Get-FunctionAppIdentityPrincipal {
    $func = Get-FunctionAppRecord
    if (-not $func) { return $null }

    $jobsClientId = Get-FunctionAppSettingValue -FunctionAppName $func.name -SettingName 'AzureWebJobsStorage__clientId'
    $result = Invoke-AzCli -Arguments @('functionapp', 'identity', 'show', '-g', $script:ResourceGroup, '-n', $func.name, '-o', 'json') -ExpectJson -AllowFailure
    if ($result.ExitCode -ne 0) { return $null }

    $systemPrincipalId = [string](Get-DictionaryValue $result.Json 'principalId')
    $principalId = $null
    $clientId = $null
    $jobsClientId = $jobsClientId.Trim()
    $userAssignedEntries = [System.Collections.Generic.List[object]]::new()

    $ua = Get-DictionaryValue $result.Json 'userAssignedIdentities'
    if ($ua -is [System.Collections.IDictionary]) {
        foreach ($key in $ua.Keys) {
            $userAssignedEntries.Add($ua[$key])
        }
    }
    elseif ($null -ne $ua) {
        foreach ($prop in $ua.PSObject.Properties) {
            $userAssignedEntries.Add($prop.Value)
        }
    }

    foreach ($entry in $userAssignedEntries) {
        $entryClient = [string](Get-DictionaryValue $entry 'clientId')
        $entryPrincipal = [string](Get-DictionaryValue $entry 'principalId')
        if ($jobsClientId -and $entryClient -and ($entryClient -ieq $jobsClientId)) {
            $principalId = $entryPrincipal
            $clientId = $entryClient
            break
        }
        if (-not $principalId -and $entryPrincipal) {
            $principalId = $entryPrincipal
            $clientId = $entryClient
        }
    }

    if ($jobsClientId -and (-not $clientId -or $clientId -ine $jobsClientId)) {
        throw "AzureWebJobsStorage__clientId '$jobsClientId' on '$($func.name)' does not match a user-assigned identity. Queue RBAC must target that identity, not the system-assigned principal."
    }

    if (-not $principalId) { $principalId = $systemPrincipalId }
    if (-not $clientId) { $clientId = $jobsClientId }
    if (-not $principalId) { return $null }

    $func.jobsIdentityPrincipalId = $principalId
    $func.identityClientId = $clientId
    $func.principalId = $systemPrincipalId
    $script:Inventory.resources.functionApp = $func
    Save-StagingInventory
    return [ordered]@{ principalId = $principalId; clientId = $clientId }
}

function Sync-FunctionAsyncChatAppSettings {
    $func = Get-FunctionAppRecord
    if (-not $func) { return }

    $identity = Get-FunctionAppIdentityPrincipal
    $pairs = @("Chat__AgentTurnQueueName=$($script:DefaultAgentTurnQueueName)")
    $applied = [ordered]@{ Chat__AgentTurnQueueName = $script:DefaultAgentTurnQueueName }

    if ($identity -and $identity.clientId) {
        $cid = [string]$identity.clientId
        $pairs += "AZURE_CLIENT_ID=$cid"
        $pairs += "AzureWebJobsStorage__clientId=$cid"
        $applied['AZURE_CLIENT_ID'] = $cid
        $applied['AzureWebJobsStorage__clientId'] = $cid
    }

    if ($identity -and $identity.principalId) {
        Write-Host "Jobs storage RBAC principal (user-assigned): $($identity.principalId) clientId=$($identity.clientId)"
    }

    Write-Host "Setting async chat app settings on '$($func.name)'."
    Invoke-AzCli -Arguments (@(
        'functionapp', 'config', 'appsettings', 'set',
        '-g', $script:ResourceGroup,
        '-n', $func.name,
        '--settings'
    ) + $pairs) | Out-Null

    if (-not $script:Inventory.functionAppSettings) {
        $script:Inventory.functionAppSettings = [ordered]@{}
    }
    foreach ($key in $applied.Keys) {
        $script:Inventory.functionAppSettings[$key] = $applied[$key]
    }
    Save-StagingInventory
}