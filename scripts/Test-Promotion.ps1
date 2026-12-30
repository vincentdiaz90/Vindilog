#requires -Version 7.4
param([string]$Target,[long]$ArtifactId,[string]$Solution,[string]$Sha,[string]$Version)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Release.ps1"
if ($Target -ceq 'test') { return }
$policy = Get-Content "$PSScriptRoot/environments.json" -Raw | ConvertFrom-Json -AsHashtable
$previous = $policy.predecessors[$Target]
if (!$previous -or !$policy.targets[$previous] -or $policy.targets[$previous] -eq $policy.targets[$Target]) { throw 'Étape précédente invalide.' }
if (!$env:PROMOTION_APPROVAL) { throw "Approbation manquante pour $Target." }
$approval = $env:PROMOTION_APPROVAL | ConvertFrom-Json
if ($approval.artifactId -ne $ArtifactId -or $approval.sha256 -ne $Sha -or
    $approval.target -cne $Target -or $approval.solution -cne $Solution -or
    $approval.targetUrl -ne $policy.targets[$Target] -or $approval.decision -cne 'approved' -or
    [datetimeoffset]$approval.expires -le [datetimeoffset]::UtcNow) { throw 'Approbation invalide ou expirée.' }
$receiptId = [long]$approval.receiptId
$artifact = Read-ReleaseApi "artifacts/$receiptId"
$workflow = Read-ReleaseApi 'workflows/deploy-test.yml'
if ($artifact.expired -or !(Test-ReleaseRun $artifact $workflow.id) -or
    $artifact.name -cne "receipt-$previous-$ArtifactId-$($artifact.workflow_run.id)") { throw 'Preuve non admissible.' }
$file = Join-Path $env:RUNNER_TEMP 'prior.json'
Expand-VerifiedFile $receiptId $artifact.digest 'receipt.json' $file
$receipt = Get-Content $file -Raw | ConvertFrom-Json
if ($receipt.action -cne 'import' -or $receipt.target -cne $previous -or $receipt.url -ne $policy.targets[$previous] -or
    $receipt.solution -cne $Solution -or $receipt.sha256 -ne $Sha -or $receipt.artifactId -ne $ArtifactId -or
    $receipt.version -ne $Version -or $receipt.run -ne $artifact.workflow_run.id) { throw 'Preuve incompatible avec la promotion.' }
Write-Host "Promotion autorisée : $previous vers $Target."
