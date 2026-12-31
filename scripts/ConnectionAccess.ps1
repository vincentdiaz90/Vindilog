#requires -Version 5.1
# Exécuter côté propriétaire. Aucun jeton utilisateur dans GitHub Actions.
function Get-AccessTokenForResource($Cli, $Resource, $Tenant) {
    $token = & $Cli account get-access-token --resource $Resource --tenant $Tenant --query accessToken -o tsv
    if ($LASTEXITCODE -or !$token) { throw "Session Azure indisponible pour $Resource." }
    @{Authorization="Bearer $token"}
}

function Get-ConnectionAccessState($Endpoint, [guid]$EnvironmentId, $Headers, [guid]$ObjectId) {
    # La vue propriétaire peut masquer les droits directs des principaux de service.
    $scope = "/providers/Microsoft.PowerApps/scopes/admin/environments/$EnvironmentId/apis/"
    $adminEndpoint = $Endpoint.Replace('/providers/Microsoft.PowerApps/apis/', $scope)
    $acl = Invoke-RestMethod "$adminEndpoint/permissions?api-version=2017-06-01" -Headers $Headers -ErrorAction Stop
    if ($null -eq $acl.value -or $acl.nextLink) { throw 'Liste des droits incomplète.' }
    $roles = @($acl.value | Where-Object { $_.properties.principal.id -eq $ObjectId.ToString() })
    if (!$roles.Count) { return 'Absent' }
    if ($roles.Count -ne 1 -or $roles[0].properties.roleName -notin 'Owner','CanEdit','CanViewWithShare','CanView') {
        throw 'Attribution inconnue ou ambiguë.'
    }
    $roles[0].properties.roleName
}

function Sync-ConnectionAccess($Plan, [guid]$EnvironmentId, [guid]$ObjectId, $Headers, [switch]$Apply, [switch]$Prompt) {
    if ($ObjectId -eq [guid]::Empty -or $EnvironmentId -eq [guid]::Empty) { throw 'Identité ou cible vide.' }
    $query = "api-version=2016-11-01&%24filter=environment%20eq%20%27$EnvironmentId%27"
    $pending = @()
    foreach ($binding in ($Plan.Bindings | Sort-Object ConnectorId,ConnectionId -Unique)) {
        $apiName = ($binding.ConnectorId -split '/')[-1]
        $id = $binding.ConnectionId
        if ($apiName -notmatch '^shared_[a-z0-9_.-]+$' -or $id -notmatch '^[a-z0-9][a-z0-9_.-]+$') { throw 'Connexion invalide.' }
        $endpoint = "https://api.powerapps.com/providers/Microsoft.PowerApps/apis/$apiName/connections/$id"
        $item = Invoke-RestMethod "$($endpoint)?$query" -Headers $Headers -ErrorAction Stop
        if ($item.properties.environment.name -ne $EnvironmentId.ToString() -or $item.name -ne $id -or
            $item.properties.apiId -ne "/providers/Microsoft.PowerApps/apis/$apiName" -or
            'Connected' -notin $item.properties.statuses.status) { throw "Connexion hors cible ou inactive pour $apiName." }
        $role = Get-ConnectionAccessState $endpoint $EnvironmentId $Headers $ObjectId
        Write-Host "$apiName · $($item.properties.displayName) · $id · $role"
        if ($role -eq 'Absent') { $pending += $endpoint }
    }
    if (!$pending.Count) { Write-Host 'Aucun droit à ajouter sur les connexions résolues.'; return }
    if ($Prompt) {
        $Apply = (Read-Host "Autoriser l’utilisation (CanView) de ces $($pending.Count) connexions manquantes par $ObjectId avec les droits du compte connecté ? (O/N)") -eq 'O'
    }
    if (!$Apply) { Write-Host 'Lecture seule. Aucun changement.'; return }
    $body = @{ put=@(@{properties=@{roleName='CanView';principal=@{id=$ObjectId.ToString()}}});delete=@() } | ConvertTo-Json -Depth 8
    foreach ($endpoint in $pending) {
        if ((Get-ConnectionAccessState $endpoint $EnvironmentId $Headers $ObjectId) -ne 'Absent') { continue }
        $null = Invoke-RestMethod "$endpoint/modifyPermissions?$query" -Method Post -Headers $Headers -Body $body -ContentType 'application/json' -ErrorAction Stop
        for ($i=0; $i -lt 3; $i++) {
            if ($i) { Start-Sleep -Seconds 2 }
            $role = Get-ConnectionAccessState $endpoint $EnvironmentId $Headers $ObjectId
            if ($role -ne 'Absent') { break }
        }
        if ($role -ne 'CanView') { throw "CanView non confirmé pour $endpoint. Vérifier les droits avant reprise." }
        Write-Host "CanView vérifié · $endpoint"
    }
}

function Invoke-ConnectionAccess($Template, $Destination, $SolutionName, [guid]$ApplicationId, [switch]$Apply, [switch]$Prompt) {
    if ($env:GITHUB_ACTIONS) { throw 'Exécution locale uniquement.' }
    $url = & "$PSScriptRoot/Select-Environment.ps1" targets $Destination.Alias $SolutionName
    if ($url -ne $Destination.Url) { throw 'Destination incohérente.' }
    if (!$Template.ConnectionReferences.Count) { Write-Host 'Aucune référence de connexion.'; return }
    $rules = Get-ConnectionRules $env:VINDILOG_CONNECTIONS
    $plan = Resolve-ConnectionReferences $Template $Destination $SolutionName $rules
    foreach ($issue in $plan.Issues) { Write-Warning $issue }
    if (!$plan.Bindings.Count) { throw 'Aucune connexion résolue à contrôler.' }
    $cli = (Get-Command az -ErrorAction SilentlyContinue).Source
    if (!$cli) { $cli = "$env:ProgramFiles/Microsoft SDKs/Azure/CLI2/wbin/az.cmd" }
    $tenant = & $cli account show --query tenantId -o tsv
    if ($LASTEXITCODE -or !([guid]$tenant)) { throw 'Connexion Azure requise.' }
    $sp = & $cli ad sp show --id $ApplicationId.ToString() --query '{id:id,appId:appId,displayName:displayName,enabled:accountEnabled}' -o json | ConvertFrom-Json
    if ($LASTEXITCODE -or !$sp.enabled -or $sp.appId -ne $ApplicationId.ToString()) { throw 'Application Entra non vérifiée.' }
    $dvHeaders = Get-AccessTokenForResource $cli $url $tenant
    $users = Invoke-RestMethod "$url/api/data/v9.2/systemusers?%24select=azureactivedirectoryobjectid,isdisabled&%24filter=applicationid%20eq%20$ApplicationId" -Headers $dvHeaders
    if ($users.value.Count -ne 1 -or $users.value[0].isdisabled -ne $false -or $users.value[0].azureactivedirectoryobjectid -ne $sp.id) {
        throw 'Le principal Entra ne correspond pas à un utilisateur applicatif actif de la cible.'
    }
    Write-Host "$url · $($sp.displayName) · application $ApplicationId · objet $($sp.id)"
    $headers = Get-AccessTokenForResource $cli 'https://service.powerapps.com/' $tenant
    Sync-ConnectionAccess $plan $Destination.Id $sp.id $headers -Apply:$Apply -Prompt:$Prompt
    if (!$plan.Ready) { throw 'Couverture partielle. Corriger les références non résolues puis relancer.' }
}

function Get-DeploymentClientId([string]$AliasName) {
    foreach ($scope in 'environment','repository') {
        $options = @('variable','list','-R',$repo,'--json','name,value')
        if ($scope -eq 'environment') { $options += @('--env',"vindilog-$AliasName") }
        $vars = Invoke-GitHub @options | Out-String | ConvertFrom-Json
        foreach ($entry in $vars) {
            if ($entry.name -eq 'DATAVERSE_APP_ID' -and $entry.value) { return [guid]$entry.value }
        }
    }
    # Même valeur de repli que le workflow, uniquement pour ce dépôt et cette cible.
    if ($repo -eq 'vincentdiaz90/Vindilog' -and $AliasName -eq 'test') {
        return [guid]'f7203e38-21a2-4c7b-b97a-6ce95ee08f73'
    }
    throw "Définir DATAVERSE_APP_ID dans vindilog-$AliasName."
}
