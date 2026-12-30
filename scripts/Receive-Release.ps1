#requires -Version 7.4
param([long]$ArtifactId,[string]$Solution,[string]$Target,[string]$TargetUrl)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Release.ps1"
$a = Read-ReleaseApi "artifacts/$ArtifactId"
$workflow = Read-ReleaseApi 'workflows/export-vindilog.yml'
if ($ArtifactId -lt 1 -or $a.id -ne $ArtifactId -or $a.expired -or !(Test-ReleaseRun $a $workflow.id)) {
    throw 'Origine ou validité du paquet non confirmée.'
}
if ($a.name -cnotmatch "^$Solution-managed-(\d+\.\d+\.\d+\.\d+)-\d+-\d+(?:-from-([a-z0-9-]+\.crm\d*\.dynamics\.com))?$") {
    throw 'Nom du paquet incompatible.'
}
$version = $Matches[1]
$origin = $Matches[2]
if ($origin -eq ([uri]$TargetUrl).Host) { throw 'Destination identique à la source.' }
$null = New-Item -ItemType Directory artifacts
$zipName = "$($Solution)_managed.zip"
$path = Join-Path (Resolve-Path artifacts).Path $zipName
Expand-VerifiedFile $ArtifactId $a.digest $zipName $path
$sha = (Get-FileHash -LiteralPath $path).Hash
$runId = $a.workflow_run.id
$files = Read-ReleaseApi "runs/$runId/artifacts?per_page=100"
$manifest = @($files.artifacts | Where-Object name -eq "release-$ArtifactId")
if ($manifest.Count -eq 1) {
    $file = Join-Path $env:RUNNER_TEMP 'release.json'
    Expand-VerifiedFile $manifest[0].id $manifest[0].digest 'release.json' $file
    $m = Get-Content $file -Raw | ConvertFrom-Json
    if ($m.packageSHA256 -ne $sha -or $m.workflowCommit -ne $a.workflow_run.head_sha -or
        $m.solution -cne $Solution -or $m.version -ne $version -or $m.artifactId -ne $ArtifactId -or
        $m.runId -ne $runId -or $m.source -ne "https://$origin") { throw 'Manifeste de livraison incohérent.' }
} elseif ($Target -cne 'test') {
    throw 'Manifeste obligatoire pour une promotion.'
} else { Write-Warning 'Artefact historique sans manifeste. Utilisation limitée à TEST.' }
"sha=$sha","version=$version","run_id=$runId" | Add-Content $env:GITHUB_OUTPUT
Write-Host "Artefact $ArtifactId vérifié : $Solution $version ($sha)"
