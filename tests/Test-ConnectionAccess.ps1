#requires -Version 5.1
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../scripts/ConnectionAccess.ps1"
$environment=[guid]::NewGuid()
$principal=[guid]::NewGuid()
$binding=[pscustomobject]@{ConnectorId='shared_demo';ConnectionId='demo-id'}
$plan=@{Bindings=@($binding,$binding)}
$state=@{Writes=0;Role='';Target=$environment.ToString()}
function Invoke-RestMethod($Uri,$Headers,$Method,$Body,$ContentType,$ErrorAction) {
    if ($Uri -like '*/permissions[?]*') {
        if ($Uri -ne "https://api.powerapps.com/providers/Microsoft.PowerApps/scopes/admin/environments/$environment/apis/shared_demo/connections/demo-id/permissions?api-version=2017-06-01") {
            throw 'La vue propriétaire masque les droits du principal'
        }
        $entries=@()
        if ($state.Role) { $entries+=@{properties=@{principal=@{id=$principal.ToString()};roleName=$state.Role}} }
        return @{value=$entries}
    }
    if ($Method -eq 'Post') {
        $request=$Body|ConvertFrom-Json
        $props=$request.put[0].properties
        if ($request.put.Count -ne 1 -or $request.delete.Count -or $props.roleName -ne 'CanView' -or
            $props.principal.id -ne $principal.ToString() -or $Uri -notlike '*/modifyPermissions[?]*') { throw 'Droits excessifs' }
        $state.Writes++
        $state.Role='CanView'
        return
    }
    @{name='demo-id';properties=@{environment=@{name=$state.Target};apiId='/providers/Microsoft.PowerApps/apis/shared_demo';statuses=@([pscustomobject]@{status='Connected'})}}
}
Sync-ConnectionAccess $plan $environment $principal @{}
if ($state.Writes) { throw 'Écriture pendant audit' }
Sync-ConnectionAccess $plan $environment $principal @{} -Apply
Sync-ConnectionAccess $plan $environment $principal @{} -Apply
if ($state.Writes -ne 1) { throw 'Attribution manquante ou répétée' }
$state.Role='Owner'
Sync-ConnectionAccess $plan $environment $principal @{} -Apply
$state.Target=[guid]::NewGuid().ToString()
try {
    Sync-ConnectionAccess $plan $environment $principal @{} -Apply
    throw 'Cible incorrecte acceptée'
} catch { if ($_.Exception.Message -notmatch 'hors cible') { throw } }
if ($state.Writes -ne 1) { throw 'Droits existants modifiés' }
Write-Host 'Accès aux connexions OK'
