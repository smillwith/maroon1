# Phase appservice: reuse the selected plan and web app, or create the missing one of each.

function New-PlanRecord {
    param($Item, $Previous, [string]$Origin, [string]$Note)
    $record = New-SelectedRecord -Type 'appServicePlan' -Item $Item -Previous $Previous
    if ($Origin) { $record.origin = $Origin }
    if ($Note) { $record.note = $Note }
    return (Add-ArmDetails $record)
}

function Invoke-AppServicePhase {
    Write-Host '== Phase appservice =='
    try {
        $plans = Get-Candidates -All (Get-GroupResources) -Types $script:ResourceTypes.appServicePlan -Workload 'web'
        $planChoice = Select-StagingResource $plans
        if ($planChoice.selected) {
            $plan = New-PlanRecord -Item $planChoice.selected -Previous $script:Inventory.resources.appServicePlan
            Write-Host "Reusing App Service plan '$($plan.name)'."
        }
        else {
            $planName = Resolve-CreateName 'appServicePlan'
            $created = New-ResourceInPreferredRegion -Create {
                param($Location)
                Write-Host "Creating Linux App Service plan '$planName' in $Location (B1)."
                $result = Invoke-AzCli -Arguments @(
                    'appservice', 'plan', 'create',
                    '-g', $script:ResourceGroup,
                    '-n', $planName,
                    '--sku', 'B1',
                    '--is-linux',
                    '--location', $Location,
                    '--tags', 'environment=staging', 'app=maroon1',
                    '-o', 'json'
                ) -ExpectJson
                return $result.Json
            }
            $planItem = [ordered]@{
                name     = $planName
                id       = [string](Get-DictionaryValue $created.result 'id')
                location = ConvertTo-LocationName $created.location
                kind     = $null
            }
            $plan = New-PlanRecord -Item $planItem -Previous $null -Origin 'created' -Note "Created in $($created.location). Linux B1."
            $plan.origin = 'created'
            $plan.sku = 'B1'
            $plan.linux = $true
        }
        $script:Inventory.resources.appServicePlan = $plan
        Save-StagingInventory

        if ($plan.linux -eq $false) {
            throw "Selected App Service plan '$($plan.name)' is not a Linux plan. A second plan was not created."
        }

        $sites = Get-Candidates -All (Get-GroupResources) -Types $script:ResourceTypes.webApp -Workload 'web'
        $siteChoice = Select-StagingResource $sites
        if ($siteChoice.selected) {
            $previous = $script:Inventory.resources.webApp
            $site = New-SelectedRecord -Type 'webApp' -Item $siteChoice.selected -Previous $previous
            $site = Add-ArmDetails $site
            Add-WebAppImage $site
            Write-Host "Reusing web app '$($site.name)'."
        }
        else {
            $siteName = Resolve-CreateName 'webApp'
            Write-Host "Creating web app '$siteName' on plan '$($plan.name)' with placeholder image $($script:PlaceholderImage)."
            $result = Invoke-AzCli -Arguments @(
                'webapp', 'create',
                '-g', $script:ResourceGroup,
                '-p', $plan.name,
                '-n', $siteName,
                '--deployment-container-image-name', $script:PlaceholderImage,
                '--tags', 'environment=staging', 'app=maroon1',
                '-o', 'json'
            ) -ExpectJson
            $site = [ordered]@{
                type             = 'webApp'
                status           = 'selected'
                origin           = 'created'
                name             = $siteName
                id               = [string](Get-DictionaryValue $result.Json 'id')
                location         = $plan.location
                containerImage   = $script:PlaceholderImage
                placeholderImage = $true
                note             = 'Container image is a public placeholder until a later deploy.'
            }
            if ($site.id) {
                $site = Add-ArmDetails $site
                $site.origin = 'created'
                $site.placeholderImage = $true
                $site.containerImage = $script:PlaceholderImage
                $site.note = 'Container image is a public placeholder until a later deploy.'
            }
        }
        $script:Inventory.resources.webApp = $site
        Save-StagingInventory
    }
    catch {
        $message = $_.Exception.Message
        if ($message -match '(?i)quota') {
            $planRecord = New-MissingRecord 'appServicePlan'
            $planRecord.note = 'Not created. Plan creation was rejected because the B1 quota is 0 in eastus, eastus2, and southcentralus. Request at least 1 B1 App Service instance (https://aka.ms/azure-quota, provider App Service), then re-run -Phase appservice.'
            $script:Inventory.resources.appServicePlan = $planRecord
            $webRecord = New-MissingRecord 'webApp'
            $webRecord.note = 'Not created because the App Service plan was not created.'
            $script:Inventory.resources.webApp = $webRecord
            Save-StagingInventory
        }
        throw
    }
    finally {
        Complete-Phase 'appservice'
    }
}
