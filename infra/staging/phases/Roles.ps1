# Phase roles: enable the web app identity and assign each resource-scoped role.
# One failed assignment is recorded. The next run retries failed rows.

$script:RoleSpecs = @(
    @{ Key = 'web-acr'; AssigneeKind = 'webApp'; Role = 'AcrPull'; ScopeType = 'containerRegistry' }
    @{ Key = 'web-appconfig'; AssigneeKind = 'webApp'; Role = 'App Configuration Data Reader'; ScopeType = 'appConfiguration' }
    @{ Key = 'web-kv'; AssigneeKind = 'webApp'; Role = 'Key Vault Secrets User'; ScopeType = 'keyVault' }
    @{ Key = 'web-storage'; AssigneeKind = 'webApp'; Role = 'Storage Blob Data Contributor'; ScopeType = 'storageAccount' }
    @{ Key = 'web-foundry'; AssigneeKind = 'webApp'; Role = 'Azure AI User'; ScopeType = 'foundry' }
    @{ Key = 'func-jobs-storage-queue'; AssigneeKind = 'functionApp'; Role = 'Storage Queue Data Contributor'; ScopeType = 'jobsStorageAccount' }
    @{ Key = 'func-jobs-storage-queue-reader'; AssigneeKind = 'functionApp'; Role = 'Storage Queue Data Reader'; ScopeType = 'jobsStorageAccount' }
    @{ Key = 'func-jobs-storage-queue-processor'; AssigneeKind = 'functionApp'; Role = 'Storage Queue Data Message Processor'; ScopeType = 'jobsStorageAccount' }
    @{ Key = 'func-jobs-storage-blob'; AssigneeKind = 'functionApp'; Role = 'Storage Blob Data Contributor'; ScopeType = 'jobsStorageAccount' }
    @{ Key = 'user-appconfig'; AssigneeKind = 'signedInUser'; Role = 'App Configuration Data Reader'; ScopeType = 'appConfiguration' }
    @{ Key = 'user-kv'; AssigneeKind = 'signedInUser'; Role = 'Key Vault Secrets User'; ScopeType = 'keyVault' }
)

function Set-RoleRow {
    param($Row)
    $rows = New-Object System.Collections.Generic.List[object]
    $replaced = $false
    foreach ($existing in (ConvertTo-ObjectArray $script:Inventory.roleAssignments)) {
        if ($existing.key -eq $Row.key) {
            $rows.Add($Row)
            $replaced = $true
        }
        else {
            $rows.Add($existing)
        }
    }
    if (-not $replaced) { $rows.Add($Row) }
    $script:Inventory.roleAssignments = $rows
    Save-StagingInventory
}

function Get-RoleAssigneeLabel {
    param([string]$AssigneeKind)
    switch ($AssigneeKind) {
        'webApp' { return 'Web app identity' }
        'functionApp' { return 'Function app identity' }
        default { return 'Signed-in user' }
    }
}

function New-RoleRow {
    param($Spec, [string]$Status, [string]$Detail, [string]$AssignmentId, [string]$ScopeId)
    [ordered]@{
        key          = $Spec.Key
        assignee     = (Get-RoleAssigneeLabel $Spec.AssigneeKind)
        assigneeKind = $Spec.AssigneeKind
        role         = $Spec.Role
        scope        = if ($Spec.ScopeType -eq 'jobsStorageAccount') {
            $script:TypeLabels.jobsStorageAccount
        }
        else {
            $script:TypeLabels[$Spec.ScopeType]
        }
        scopeId      = $ScopeId
        status       = $Status
        detail       = $Detail
        assignmentId = $AssignmentId
    }
}

function Enable-WebAppIdentity {
    $web = $script:Inventory.resources.webApp
    if ($web.status -ne 'selected' -or -not $web.name) {
        Write-Host 'No web app is selected. Web app role rows will be blocked.'
        return
    }
    Write-Host "Ensuring a system-assigned identity on web app '$($web.name)'."
    $result = Invoke-AzCli -Arguments @('webapp', 'identity', 'assign', '-g', $script:ResourceGroup, '-n', $web.name, '-o', 'json') -ExpectJson
    $principal = [string](Get-DictionaryValue $result.Json 'principalId')
    if (-not $principal) { throw "Identity assign on '$($web.name)' did not return a principal id." }
    $web.principalId = $principal
    $script:Inventory.resources.webApp = $web
    Save-StagingInventory
    Write-Host "Web app principal id: $principal"
}

function Set-AcrManagedIdentityPull {
    $web = $script:Inventory.resources.webApp
    $registry = $script:Inventory.resources.containerRegistry
    if ($web.status -ne 'selected' -or $registry.status -ne 'selected') {
        $script:Inventory.webAppAcrUseManagedIdentityCreds = $false
        Save-StagingInventory
        Write-Host 'Skipping acrUseManagedIdentityCreds because the web app or registry is missing.'
        return
    }
    Write-Host "Setting acrUseManagedIdentityCreds on '$($web.name)'."
    Invoke-AzCli -Arguments @(
        'webapp', 'config', 'set',
        '-g', $script:ResourceGroup,
        '-n', $web.name,
        '--generic-configurations', '{"acrUseManagedIdentityCreds": true}'
    ) | Out-Null
    $script:Inventory.webAppAcrUseManagedIdentityCreds = $true
    Save-StagingInventory
}

function Get-RoleDefinitionId {
    param([string]$RoleName)
    $result = Invoke-AzCli -Arguments @('role', 'definition', 'list', '--name', $RoleName, '--query', '[0].id', '-o', 'tsv')
    if (-not $result.Text) { throw "Role definition '$RoleName' was not found." }
    return $result.Text.Trim()
}

function Test-SameRole {
    param($Assignment, [string]$RoleName, [string]$RoleId)
    $name = [string](Get-DictionaryValue $Assignment 'roleDefinitionName')
    if ($name -eq $RoleName) { return $true }
    $id = [string](Get-DictionaryValue $Assignment 'roleDefinitionId')
    if (-not $id -or -not $RoleId) { return $false }
    return (($id -split '/')[-1] -eq ($RoleId -split '/')[-1])
}

function Test-SamePrincipal {
    param($Assignment, [string]$ObjectId, [string]$Name)
    $principalId = [string](Get-DictionaryValue $Assignment 'principalId')
    if ($ObjectId -and $principalId -and $principalId -eq $ObjectId) { return $true }
    $principalName = [string](Get-DictionaryValue $Assignment 'principalName')
    if ($Name -and $principalName -and ($principalName.ToLowerInvariant() -eq $Name.ToLowerInvariant())) { return $true }
    return $false
}

function Find-ExistingAssignment {
    param([string]$ScopeId, [string]$RoleName, [string]$RoleId, [string]$ObjectId, [string]$PrincipalName)
    $result = Invoke-AzCli -Arguments @(
        'role', 'assignment', 'list',
        '--scope', $ScopeId,
        '--query', '[].{id:id,principalId:principalId,principalName:principalName,roleDefinitionId:roleDefinitionId,roleDefinitionName:roleDefinitionName,scope:scope}',
        '-o', 'json'
    ) -ExpectJson
    foreach ($assignment in (ConvertTo-ObjectArray $result.Json)) {
        if ((Test-SameRole $assignment $RoleName $RoleId) -and (Test-SamePrincipal $assignment $ObjectId $PrincipalName)) {
            return $assignment
        }
    }
    return $null
}

function Test-PrincipalDelay {
    param([string]$Message)
    return $Message -match '(?i)PrincipalNotFound|does not exist in the directory|cannot be resolved|PrincipalNotFoundInDirectory'
}

function Grant-RoleSpec {
    param($Spec)
    $target = if ($Spec.ScopeType -eq 'jobsStorageAccount') {
        $script:Inventory.resources.jobsStorageAccount
    }
    else {
        $script:Inventory.resources[$Spec.ScopeType]
    }
    $scopeId = if ($target) { [string]$target.id } else { $null }
    if (-not $target -or $target.status -ne 'selected' -or -not $scopeId) {
        $detail = if ($Spec.ScopeType -eq 'jobsStorageAccount') {
            'Jobs storage account is unknown. Run discover + roles after the function app has AzureWebJobsStorage settings.'
        }
        else {
            'Target resource was not found in the group.'
        }
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail $detail -ScopeId $scopeId)
        return
    }
    if ($Spec.ScopeType -eq 'keyVault' -and $target.rbacEnabled -ne $true) {
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Key Vault is using access policies. RBAC was not enabled, so Key Vault Secrets User was not assigned.' -ScopeId $scopeId)
        return
    }

    $objectId = $null
    $principalName = $null
    $principalType = 'ServicePrincipal'
    if ($Spec.AssigneeKind -eq 'webApp') {
        $objectId = [string]$script:Inventory.resources.webApp.principalId
        if (-not $objectId) {
            Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Web app identity is not available.' -ScopeId $scopeId)
            return
        }
    }
    elseif ($Spec.AssigneeKind -eq 'functionApp') {
        $identity = Get-FunctionAppIdentityPrincipal
        if (-not $identity -or -not $identity.principalId) {
            Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Function app identity is not available.' -ScopeId $scopeId)
            return
        }
        $objectId = [string]$identity.principalId
    }
    else {
        $principalType = 'User'
        $objectId = [string]$script:Inventory.signedInUser.objectId
        $principalName = [string]$script:Inventory.signedInUser.name
        if (-not $objectId -and -not $principalName) {
            Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Signed-in user could not be resolved.' -ScopeId $scopeId)
            return
        }
    }

    $roleId = Get-RoleDefinitionId $Spec.Role
    $existing = Find-ExistingAssignment -ScopeId $scopeId -RoleName $Spec.Role -RoleId $roleId -ObjectId $objectId -PrincipalName $principalName
    if ($existing) {
        $existingScope = [string](Get-DictionaryValue $existing 'scope')
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'already present' -Detail "Existing assignment scope: $existingScope" -AssignmentId ([string](Get-DictionaryValue $existing 'id')) -ScopeId $scopeId)
        Write-Host "$($Spec.Role) on $($Spec.ScopeType) is already present."
        return
    }

    $arguments = @('role', 'assignment', 'create', '--role', $Spec.Role, '--scope', $scopeId, '-o', 'json')
    if ($objectId) {
        $arguments += @('--assignee-object-id', $objectId, '--assignee-principal-type', $principalType)
    }
    else {
        $arguments += @('--assignee', $principalName)
    }

    $attempt = 0
    while ($true) {
        $attempt++
        $result = Invoke-AzCli -Arguments $arguments -ExpectJson -AllowFailure
        if ($result.ExitCode -eq 0) {
            Set-RoleRow (New-RoleRow -Spec $Spec -Status 'assigned' -Detail "Created on attempt $attempt." -AssignmentId ([string](Get-DictionaryValue $result.Json 'id')) -ScopeId $scopeId)
            $scopeLabel = if ($Spec.ScopeType -eq 'jobsStorageAccount') { $script:TypeLabels.jobsStorageAccount } else { $script:TypeLabels[$Spec.ScopeType] }
            Write-Host "Assigned $($Spec.Role) on $scopeLabel."
            return
        }
        if ($result.Text -match '(?i)RoleAssignmentExists|already exists') {
            Set-RoleRow (New-RoleRow -Spec $Spec -Status 'already present' -Detail 'The assignment already existed when create was attempted.' -ScopeId $scopeId)
            return
        }
        if ((Test-PrincipalDelay $result.Text) -and $attempt -lt 6) {
            Write-Host "Principal is not visible in Azure AD yet. Waiting 10 seconds (attempt $attempt of 5)."
            Start-Sleep -Seconds 10
            continue
        }
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'failed' -Detail $result.Text -ScopeId $scopeId)
        $scopeLabel = if ($Spec.ScopeType -eq 'jobsStorageAccount') { $script:TypeLabels.jobsStorageAccount } else { $script:TypeLabels[$Spec.ScopeType] }
        Write-Host "Failed $($Spec.Role) on $scopeLabel. Continuing with the remaining roles."
        return
    }
}

function Update-SqlEntraAdmin {
    $server = $script:Inventory.resources.sqlServer
    if ($server.status -ne 'selected' -or -not $server.name) {
        $script:Inventory.sqlEntraAdmin = [ordered]@{
            set    = $null
            login  = $null
            detail = 'No SQL server is selected, so the Entra admin was not checked.'
        }
        Save-StagingInventory
        return
    }
    $result = Invoke-AzCli -Arguments @('sql', 'server', 'ad-admin', 'list', '-g', $script:ResourceGroup, '-s', $server.name, '-o', 'json') -ExpectJson -AllowFailure
    if ($result.ExitCode -ne 0) {
        $script:Inventory.sqlEntraAdmin = [ordered]@{
            set    = $null
            login  = $null
            detail = "Could not read the Entra admin: $($result.Text)"
        }
        Save-StagingInventory
        return
    }
    $admins = ConvertTo-ObjectArray $result.Json
    if ($admins.Count -eq 0) {
        $script:Inventory.sqlEntraAdmin = [ordered]@{
            set    = $false
            login  = $null
            detail = 'No Entra administrator is set. Firewall rules, passwords, and database users were not changed.'
        }
    }
    else {
        $login = [string](Get-DictionaryValue $admins[0] 'login')
        $script:Inventory.sqlEntraAdmin = [ordered]@{
            set    = $true
            login  = $login
            detail = 'Firewall rules, passwords, and database users were not changed.'
        }
    }
    Save-StagingInventory
}

function Invoke-RolesPhase {
    Write-Host '== Phase roles =='
    try {
        Update-FunctionJobsStorageInventory
        try { Enable-WebAppIdentity }
        catch { Write-Host "Web app identity was not enabled: $($_.Exception.Message)" }
        try { Set-AcrManagedIdentityPull }
        catch {
            $script:Inventory.webAppAcrUseManagedIdentityCreds = $false
            $script:Inventory.webAppAcrManagedIdentityDetail = $_.Exception.Message
            Save-StagingInventory
            Write-Host "acrUseManagedIdentityCreds was not set: $($_.Exception.Message)"
        }
        foreach ($spec in $script:RoleSpecs) {
            try {
                Grant-RoleSpec $spec
            }
            catch {
                $scopeId = $null
                if ($spec.ScopeType -eq 'jobsStorageAccount') {
                    $scopeId = [string]$script:Inventory.resources.jobsStorageAccount.id
                }
                else {
                    $scopeId = [string]$script:Inventory.resources[$spec.ScopeType].id
                }
                Set-RoleRow (New-RoleRow -Spec $spec -Status 'failed' -Detail $_.Exception.Message -ScopeId $scopeId)
                Write-Host "Failed $($spec.Role): $($_.Exception.Message)"
            }
        }
        try { Sync-FunctionAsyncChatAppSettings }
        catch { Write-Host "Function async chat app settings were not applied: $($_.Exception.Message)" }
        Update-SqlEntraAdmin
    }
    finally {
        Complete-Phase 'roles'
    }
}