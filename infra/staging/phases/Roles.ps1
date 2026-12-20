# Phase roles: enable the web app identity and assign each resource-scoped role.
# Function app identities are included because the staging worker reads App Configuration
# and Key Vault with DefaultAzureCredential. AZURE_CLIENT_ID selects the user-assigned identity.
# One failed assignment is recorded. The next run retries failed rows.

$script:RoleSpecs = @(
    @{ Key = 'web-acr'; AssigneeKind = 'webApp'; Role = 'AcrPull'; ScopeType = 'containerRegistry' }
    @{ Key = 'web-appconfig'; AssigneeKind = 'webApp'; Role = 'App Configuration Data Reader'; ScopeType = 'appConfiguration' }
    @{ Key = 'web-kv'; AssigneeKind = 'webApp'; Role = 'Key Vault Secrets User'; ScopeType = 'keyVault' }
    @{ Key = 'web-storage'; AssigneeKind = 'webApp'; Role = 'Storage Blob Data Contributor'; ScopeType = 'storageAccount' }
    @{ Key = 'web-foundry'; AssigneeKind = 'webApp'; Role = 'Foundry User'; ScopeType = 'foundry' }
    @{ Key = 'func-appconfig'; AssigneeKind = 'functionApp'; Role = 'App Configuration Data Reader'; ScopeType = 'appConfiguration' }
    @{ Key = 'func-kv'; AssigneeKind = 'functionApp'; Role = 'Key Vault Secrets User'; ScopeType = 'keyVault' }
    @{ Key = 'func-storage'; AssigneeKind = 'functionApp'; Role = 'Storage Blob Data Contributor'; ScopeType = 'storageAccount' }
    @{ Key = 'func-foundry'; AssigneeKind = 'functionApp'; Role = 'Foundry User'; ScopeType = 'foundry' }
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

function New-RoleRow {
    param($Spec, [string]$Status, [string]$Detail, [string]$AssignmentId, [string]$ScopeId)
    $assignee = switch ($Spec.AssigneeKind) {
        'webApp' { 'Web app identity' }
        'functionApp' { 'Function app identity' }
        default { 'Signed-in user' }
    }
    [ordered]@{
        key          = $Spec.Key
        assignee     = $assignee
        assigneeKind = $Spec.AssigneeKind
        role         = $Spec.Role
        scope        = $script:TypeLabels[$Spec.ScopeType]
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
    $target = $script:Inventory.resources[$Spec.ScopeType]
    $scopeId = if ($target) { [string]$target.id } else { $null }
    if (-not $target -or $target.status -ne 'selected' -or -not $scopeId) {
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Target resource was not found in the group.' -ScopeId $scopeId)
        return
    }
    if ($Spec.ScopeType -eq 'keyVault' -and $target.rbacEnabled -ne $true) {
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail 'Key Vault is using access policies. RBAC was not enabled, so Key Vault Secrets User was not assigned.' -ScopeId $scopeId)
        return
    }

    $principals = @(Get-RolePrincipals $Spec)
    if ($principals.Count -eq 0) {
        $blocked = switch ($Spec.AssigneeKind) {
            'webApp' { 'Web app identity is not available.' }
            'functionApp' { 'Function app identity is not available.' }
            default { 'Signed-in user could not be resolved.' }
        }
        Set-RoleRow (New-RoleRow -Spec $Spec -Status 'blocked' -Detail $blocked -ScopeId $scopeId)
        return
    }

    $roleId = Get-RoleDefinitionId $Spec.Role
    $details = New-Object System.Collections.Generic.List[string]
    $assignmentId = $null
    $status = 'already present'
    foreach ($principal in $principals) {
        $result = Grant-RoleToPrincipal -Spec $Spec -ScopeId $scopeId -RoleId $roleId -ObjectId $principal.objectId -PrincipalName $principal.principalName -PrincipalType $principal.principalType
        $label = if ($principal.label) { $principal.label } else { $principal.objectId }
        $details.Add("$label`: $($result.detail)")
        if ($result.assignmentId -and -not $assignmentId) { $assignmentId = $result.assignmentId }
        if ($result.status -eq 'failed') { $status = 'failed' }
        elseif ($result.status -eq 'assigned' -and $status -ne 'failed') { $status = 'assigned' }
    }
    Set-RoleRow (New-RoleRow -Spec $Spec -Status $status -Detail ($details -join ' ') -AssignmentId $assignmentId -ScopeId $scopeId)
}

function Get-RolePrincipals {
    param($Spec)
    $principals = New-Object System.Collections.Generic.List[object]
    if ($Spec.AssigneeKind -eq 'webApp') {
        $objectId = [string]$script:Inventory.resources.webApp.principalId
        if ($objectId) {
            $principals.Add([ordered]@{ objectId = $objectId; principalName = $null; principalType = 'ServicePrincipal'; label = 'web app' })
        }
        return $principals
    }
    if ($Spec.AssigneeKind -eq 'functionApp') {
        $functionApp = $script:Inventory.resources.functionApp
        $systemId = [string](Get-DictionaryValue $functionApp 'principalId')
        if ($systemId) {
            $principals.Add([ordered]@{ objectId = $systemId; principalName = $null; principalType = 'ServicePrincipal'; label = 'system-assigned' })
        }
        foreach ($identity in (ConvertTo-ObjectArray (Get-DictionaryValue $functionApp 'userAssignedIdentities'))) {
            $objectId = [string](Get-DictionaryValue $identity 'principalId')
            if (-not $objectId) { continue }
            $name = [string](Get-DictionaryValue $identity 'name')
            $principals.Add([ordered]@{ objectId = $objectId; principalName = $null; principalType = 'ServicePrincipal'; label = $(if ($name) { $name } else { 'user-assigned' }) })
        }
        return $principals
    }
    $objectId = [string]$script:Inventory.signedInUser.objectId
    $principalName = [string]$script:Inventory.signedInUser.name
    if ($objectId -or $principalName) {
        $principals.Add([ordered]@{ objectId = $objectId; principalName = $principalName; principalType = 'User'; label = 'signed-in user' })
    }
    return $principals
}

function Grant-RoleToPrincipal {
    param($Spec, [string]$ScopeId, [string]$RoleId, [string]$ObjectId, [string]$PrincipalName, [string]$PrincipalType)
    $existing = Find-ExistingAssignment -ScopeId $ScopeId -RoleName $Spec.Role -RoleId $RoleId -ObjectId $ObjectId -PrincipalName $PrincipalName
    if ($existing) {
        $existingScope = [string](Get-DictionaryValue $existing 'scope')
        Write-Host "$($Spec.Role) on $($Spec.ScopeType) is already present."
        return @{ status = 'already present'; detail = "Existing assignment scope: $existingScope"; assignmentId = [string](Get-DictionaryValue $existing 'id') }
    }

    $arguments = @('role', 'assignment', 'create', '--role', $Spec.Role, '--scope', $ScopeId, '-o', 'json')
    if ($ObjectId) {
        $arguments += @('--assignee-object-id', $ObjectId, '--assignee-principal-type', $PrincipalType)
    }
    else {
        $arguments += @('--assignee', $PrincipalName)
    }

    $attempt = 0
    while ($true) {
        $attempt++
        $result = Invoke-AzCli -Arguments $arguments -ExpectJson -AllowFailure
        if ($result.ExitCode -eq 0) {
            Write-Host "Assigned $($Spec.Role) on $($script:TypeLabels[$Spec.ScopeType])."
            return @{ status = 'assigned'; detail = "Created on attempt $attempt."; assignmentId = [string](Get-DictionaryValue $result.Json 'id') }
        }
        if ($result.Text -match '(?i)RoleAssignmentExists|already exists') {
            return @{ status = 'already present'; detail = 'The assignment already existed when create was attempted.'; assignmentId = $null }
        }
        if ((Test-PrincipalDelay $result.Text) -and $attempt -lt 6) {
            Write-Host "Principal is not visible in Azure AD yet. Waiting 10 seconds (attempt $attempt of 5)."
            Start-Sleep -Seconds 10
            continue
        }
        Write-Host "Failed $($Spec.Role) on $($script:TypeLabels[$Spec.ScopeType]). Continuing with the remaining roles."
        return @{ status = 'failed'; detail = $result.Text; assignmentId = $null }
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
                $scopeId = [string]$script:Inventory.resources[$spec.ScopeType].id
                Set-RoleRow (New-RoleRow -Spec $spec -Status 'failed' -Detail $_.Exception.Message -ScopeId $scopeId)
                Write-Host "Failed $($spec.Role): $($_.Exception.Message)"
            }
        }
        Update-SqlEntraAdmin
    }
    finally {
        Complete-Phase 'roles'
    }
}
