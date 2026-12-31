#requires -Version 5.1
function Resolve-ConnectionReferences($Template, $Target, [string]$Solution, $Rules, [switch]$Interactive) {
    $settings = $Template | ConvertTo-Json -Depth 20 | ConvertFrom-Json
    $issues = @()
    $resolved = @()
    $refs = @($settings.ConnectionReferences | Where-Object LogicalName)
    $seen = @{}
    foreach ($ref in $refs) {
        $key = $ref.LogicalName
        if ($key -notmatch '^[a-z0-9_]+$' -or $seen.ContainsKey($key)) { throw 'Référence invalide ou répétée.' }
        $seen[$key] = $true
        if ($ref.CustomConnectorGuid) {
            try { Resolve-TargetConnectors @{ConnectionReferences=@($ref)} $Target.Url }
            catch { $issues += "$key - connecteur personnalisé introuvable ou inaccessible"; continue }
        }
        if ($ref.ConnectorId -notmatch '^(?:/providers/Microsoft.PowerApps/apis/)?shared_[a-z0-9_.-]+$') {
            throw "Identifiant de connecteur invalide pour $key."
        }
        $resolved += $ref
    }
    $inventory = Get-AvailableConnections $Target $resolved
    $bindings = @()
    $missing = @()
    foreach ($ref in $resolved) {
        $key = $ref.LogicalName
        $apiName = ($ref.ConnectorId -split '/')[-1]
        $choices = @($inventory[$apiName])
        $pinned = $false
        foreach ($rule in "$Solution.$key",$apiName) {
            if ($Rules -and $Rules.ContainsKey($rule)) {
                $pinned = $true
                $choices = @($choices | Where-Object Id -eq $Rules[$rule])
                break
            }
        }
        if (!$choices.Count) {
            if ($pinned) { $issues += "$key - $apiName : connexion désignée non disponible" }
            else {
                $issues += "$key - $apiName : aucune connexion active visible"
                $missing += $apiName
            }
            continue
        }
        if ($choices.Count -eq 1) { $selected = $choices[0] }
        elseif ($Interactive) { $selected = Select-DeploymentItem $choices "Connexion pour $key" }
        else {
            $issues += "$key - $apiName : $($choices.Count) connexions, définir une règle"
            continue
        }
        if (!$selected.Id) { throw 'Sélection annulée.' }
        $bindings += [pscustomobject]@{LogicalName=$key; ConnectorId=$ref.ConnectorId; ConnectionId=$selected.Id}
    }
    [pscustomobject]@{
        Ready=($issues.Count -eq 0); Issues=$issues; Bindings=$bindings
        Missing=@($missing | Sort-Object -Unique); Total=$refs.Count
    }
}

function Show-ConnectionPlan($Plan, $Target, $ArtifactId) {
    Write-Host "Artefact #$ArtifactId · $($Target.Alias) · $($Plan.Bindings.Count)/$($Plan.Total) références résolues"
    foreach ($issue in $Plan.Issues) { Write-Host " - $issue" }
    if (!$Plan.Ready) {
        if ($Target.Id -match '^[a-z0-9-]+$') {
            Write-Host "https://make.powerapps.com/environments/$($Target.Id)/connections"
        } else { Write-Host "https://make.powerapps.com/ · sélectionner $($Target.Url) puis Connexions" }
        Write-Host "Après correction, reprendre le même artefact #$ArtifactId."
    }
}
