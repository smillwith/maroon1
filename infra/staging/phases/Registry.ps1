# Phase registry: reuse the selected ACR, or create one when the group has none.

function Invoke-RegistryPhase {
    Write-Host '== Phase registry =='
    try {
        $existing = Get-Candidates -All (Get-GroupResources) -Types $script:ResourceTypes.containerRegistry
        $choice = Select-StagingResource $existing
        if ($choice.selected) {
            $previous = $script:Inventory.resources.containerRegistry
            $record = New-SelectedRecord -Type 'containerRegistry' -Item $choice.selected -Previous $previous
            $script:Inventory.resources.containerRegistry = Add-ArmDetails $record
            Write-Host "Reusing container registry '$($record.name)'."
            Save-StagingInventory
            return
        }

        $name = Resolve-CreateName 'containerRegistry'
        $created = New-ResourceInPreferredRegion -Create {
            param($Location)
            Write-Host "Creating container registry '$name' in $Location (Basic, admin user off)."
            $result = Invoke-AzCli -Arguments @(
                'acr', 'create',
                '-g', $script:ResourceGroup,
                '-n', $name,
                '--sku', 'Basic',
                '--location', $Location,
                '--admin-enabled', 'false',
                '--tags', 'environment=staging', 'app=maroon1',
                '-o', 'json'
            ) -ExpectJson
            return $result.Json
        }
        $id = [string](Get-DictionaryValue $created.result 'id')
        $record = [ordered]@{
            type             = 'containerRegistry'
            status           = 'selected'
            origin           = 'created'
            name             = $name
            id               = $id
            location         = ConvertTo-LocationName $created.location
            adminUserEnabled = $false
            sku              = 'Basic'
            note             = "Created in $($created.location)."
        }
        if ($id) {
            $record = Add-ArmDetails $record
            $record.origin = 'created'
            if (-not $record.note) { $record.note = "Created in $($created.location)." }
        }
        $script:Inventory.resources.containerRegistry = $record
        Save-StagingInventory
    }
    finally {
        Complete-Phase 'registry'
    }
}
