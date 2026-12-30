#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$SourceUrl,
    [Parameter(Mandatory)][string]$Solution,
    [Parameter(Mandatory)][string]$Targets,
    [string]$ExpectedVersion,
    [string]$ExpectedSource,
    [switch]$EnforceFreshness,
    [switch]$Preview
)
$ErrorActionPreference = 'Stop'
$SourceUrl = & "$PSScriptRoot/Select-Environment.ps1" sources $SourceUrl $Solution
$filter = [uri]::EscapeDataString("uniquename eq '$Solution'")

function Get-SolutionState([string]$Url) {
    $token = az account get-access-token --resource $Url --query accessToken -o tsv --only-show-errors
    if ($LASTEXITCODE -or !$token) { throw "Authentification impossible sur $Url." }
    if ($env:GITHUB_ACTIONS) { Write-Host "::add-mask::$token" }
    $headers = @{Authorization="Bearer $token"}
    $api = "$Url/api/data/v9.2/solutions"
    $query = "${api}?`$select=solutionid,uniquename,ismanaged,version&`$filter=$filter"
    $result = Invoke-RestMethod -Uri $query -Headers $headers -MaximumRedirection 0 -TimeoutSec 60
    if ($result.value -isnot [array] -or $result.value.Count -gt 1 -or $result.'@odata.nextLink') {
        throw "Réponse Dataverse ambiguë sur $Url."
    }
    $row = $result.value[0]
    if ($row -and ($row.uniquename -cne $Solution -or $row.ismanaged -isnot [bool] -or !$row.version)) {
        throw "Solution invalide sur $Url."
    }
    @{Row=$row; Headers=$headers; Api=$api}
}

$versions = @()
foreach ($aliasName in ($Targets -split ',')) {
    $url = & "$PSScriptRoot/Select-Environment.ps1" targets $aliasName.Trim() $Solution
    if ($url -eq $SourceUrl) { throw 'Cible identique à la source.' }
    $row = (Get-SolutionState $url).Row
    if (!$row) { Write-Host "$aliasName : première installation"; continue }
    if (!$row.ismanaged) { throw "Solution non gérée sur $aliasName." }
    $versions += [version]$row.version
    Write-Host "$aliasName : $($row.version)"
}
$source = Get-SolutionState $SourceUrl
if (!$source.Row -or $source.Row.ismanaged) { throw 'Source non gérée introuvable.' }
$current = [version]$source.Row.version
if ($ExpectedSource -and "$current" -cne $ExpectedSource) { throw 'Source modifiée pendant la préparation.' }
if (@($versions | Where-Object { $_ -gt $current }).Count) {
    if (!$Preview -or $EnforceFreshness) { throw 'Source en retard sur la cible. Réconcilier les changements avant la livraison.' }
    Write-Warning 'Source en retard. La simulation ne vaut pas autorisation de livraison.'
}
$planned = & "$PSScriptRoot/Get-ExportVersion.ps1" -SourceVersion $current -TargetVersions $versions
Write-Host "$Solution : $current -> $planned"
if ($ExpectedVersion -and $ExpectedVersion -cne "$planned") {
    throw "Version prévue modifiée depuis la confirmation ($ExpectedVersion -> $planned). Relancez la sélection."
}
if (!$Preview -and $planned -gt $current) {
    $id = [guid]$source.Row.solutionid
    $headers = $source.Headers
    $headers['If-Match'] = $source.Row.'@odata.etag'
    if (!$headers['If-Match']) { throw 'Version de concurrence Dataverse absente.' }
    $body = @{version="$planned"} | ConvertTo-Json -Compress
    $null = Invoke-RestMethod -Method Patch -Uri "$($source.Api)($id)" -Headers $headers -Body $body -ContentType 'application/json' -MaximumRedirection 0 -TimeoutSec 60
    if ((Get-SolutionState $SourceUrl).Row.version -cne "$planned") { throw 'Version source non confirmée.' }
}
if ($env:GITHUB_OUTPUT) { "current=$current" >> $env:GITHUB_OUTPUT; "version=$planned" >> $env:GITHUB_OUTPUT }
