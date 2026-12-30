#requires -Version 7.4
param([string]$Solution,[string]$HostName,[version]$Source,[version]$Planned)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Release.ps1"
$path = "./$($Solution)_managed.zip"
& "$PSScriptRoot/Test-SolutionArchive.ps1" $path $Solution -ExpectedVersion $Source
$latest = Get-LatestRelease $Solution $HostName
$decision = Get-ReleaseDecision $Source $Planned $latest (Get-PackageContentId $path)
"reuse=$($decision.Reuse)" >> $env:GITHUB_OUTPUT
if ($decision.Reuse) {
    Write-Host "Contenu identique. Réutilisation du paquet #$($decision.Reuse)."
    "Paquet existant #$($decision.Reuse) · $Solution $Source" >> $env:GITHUB_STEP_SUMMARY
    @{id=$decision.Reuse;solution=$Solution} | ConvertTo-Json | Set-Content selection.json
} elseif ($Planned -ne $Source) {
    Move-Item -LiteralPath $path -Destination (Join-Path $env:RUNNER_TEMP 'candidate.zip')
}
