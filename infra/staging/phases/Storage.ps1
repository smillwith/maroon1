# Phase storage: reuse the selected storage account, or create one when the group has none.

function Invoke-StoragePhase {
    Write-Host '== Phase storage =='
    try {
        $existing = Get-Candidates -All (Get-GroupResources) -Types $script:ResourceTypes.storageAccount
        $choice = Select-StagingResource $existing
        if ($choice.selected) {
            $previous = $script:Inventory.resources.storageAccount
            $record = New-SelectedRecord -Type 'storageAccount' -Item $choice.selected -Previous $previous
            $script:Inventory.resources.storageAccount = Add-ArmDetails $record
            Write-Host "Reusing storage account '$($record.name)'."
            Save-StagingInventory
            return
        }

        $name = Resolve-CreateName 'storageAccount'
        $created = New-ResourceInPreferredRegion -Create {
            param($Location)
            Write-Host "Creating storage account '$name' in $Location (StorageV2, Standard_LRS)."
            $result = Invoke-AzCli -Arguments @(
                'storage', 'account', 'create',
                '-g', $script:ResourceGroup,
                '-n', $name,
                '--sku', 'Standard_LRS',
                '--kind', 'StorageV2',
                '--location', $Location,
                '--tags', 'environment=staging', 'app=maroon1',
                '-o', 'json'
            ) -ExpectJson
            return $result.Json
        }
        $id = [string](Get-DictionaryValue $created.result 'id')
        $record = [ordered]@{
            type     = 'storageAccount'
            status   = 'selected'
            origin   = 'created'
            name     = $name
            id       = $id
            location = ConvertTo-LocationName $created.location
            sku      = 'Standard_LRS'
            note     = "Created in $($created.location)."
        }
        if ($id) {
            $record = Add-ArmDetails $record
            $record.origin = 'created'
            if (-not $record.note) { $record.note = "Created in $($created.location)." }
        }
        $script:Inventory.resources.storageAccount = $record
        Save-StagingInventory
    }
    finally {
        Complete-Phase 'storage'
    }
}
