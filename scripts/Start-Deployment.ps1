#requires -Version 7.0
[CmdletBinding()]
param(
    [ValidateSet('Menu','Export','Deploy','Both','History','Inspect','Configure')][string]$Action='Menu',
    [ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution,
    [string]$Source,
    [string[]]$Targets,
    [long]$ArtifactId
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/Deployment.ps1"
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (!$gh) { $gh = "$env:ProgramFiles/GitHub CLI/gh.exe" }
if (!(Test-Path $gh)) { throw 'Installez GitHub CLI.' }
$origin = git -C $PSScriptRoot remote get-url origin
if ($origin -notmatch '^(https://github\.com/|git@github\.com:)([\w.-]+/[\w.-]+?)(?:\.git)?$') {
    throw 'Une origine GitHub est nécessaire.'
}
$repo = $Matches[2]
$config = Get-Content "$PSScriptRoot/environments.json" -Raw | ConvertFrom-Json -AsHashtable
& $gh auth status --hostname github.com *> $null
if ($LASTEXITCODE) {
    & $gh auth login --hostname github.com --web
    if ($LASTEXITCODE) { throw 'Authentification GitHub impossible.' }
}
$interactive = $Action -eq 'Menu'
do {
    try {
        $task = $Action
        if ($interactive) {
            Write-Host "`nPower Platform · $repo · main`n1. Exporter`n2. Déployer un artefact`n3. Exporter puis déployer`n4. Historique`n5. Diagnostic en lecture seule`n6. Configurer les connexions et variables`n0. Quitter"
            $answer = Read-Host 'Choix'
            if ($answer -eq '0') { break }
            $task = @{'1'='Export';'2'='Deploy';'3'='Both';'4'='History';'5'='Inspect';'6'='Configure'}[$answer]
            if (!$task) { throw 'Choix invalide.' }
        }
        if ($task -eq 'History') {
            Invoke-GitHub run list -R $repo --branch main -L 15 --json 'displayTitle,createdAt,status,conclusion,url' |
                Out-String | ConvertFrom-Json | ForEach-Object { "$($_.createdAt) $($_.displayTitle) $($_.status) $($_.conclusion) $($_.url)" }
            continue
        }
        if (!(Get-Command pac -ErrorAction SilentlyContinue)) { throw 'Installez Power Platform CLI.' }
        try { $inventory = Invoke-PowerPlatform env list } catch {
            if ((Read-Host 'Connexion PAC impossible. Ouvrir une authentification Microsoft ? (O/N)') -ne 'O') { throw }
            & pac auth create
            if ($LASTEXITCODE) { throw 'Connexion PAC annulée.' }
            $inventory = Invoke-PowerPlatform env list
        }
        $exportRun = 0
        if ($task -in 'Export','Both','Inspect') {
            $sources = @(Get-DeploymentEnvironments $inventory sources $config)
            $from = if ($Source) { $sources | Where-Object Alias -eq $Source } else { Select-DeploymentItem $sources 'Source' }
            if (!$from) { throw 'Source inaccessible ou non autorisée.' }
            $available = @(Get-DeploymentSolutions (Invoke-PowerPlatform solution list --environment $from.Url) | Where-Object { !$_.Managed })
            if ($Solution) { $available = @($available | Where-Object Name -ceq $Solution) }
            if ($task -eq 'Inspect') {
                $available.Label | Write-Host
            } else {
                $chosen = if ($Solution -and $available.Count -eq 1) { $available[0] } else { Select-DeploymentItem $available 'Solution non gérée' }
                if ((Read-Host "Compléter les dépendances dans $($from.Label) et exporter $($chosen.Name) ? (O/N)") -ne 'O') { continue }
                $exportRun = Start-DeploymentRun export-vindilog.yml @{source=$from.Alias;solution=$chosen.Name}
                if ($task -eq 'Export') { continue }
            }
        }
        Write-Host 'Recherche des exports réussis sur main…'
        $items = @(Get-DeploymentArtifacts $exportRun | Where-Object {
            (!$Solution -or $_.Solution -ceq $Solution) -and (!$ArtifactId -or $_.Id -eq $ArtifactId)
        })
        if ($exportRun -or $ArtifactId) {
            if ($items.Count -ne 1) { throw 'Artefact absent ou ambigu.' }
            $artifact = $items[0]
        } else { $artifact = Select-DeploymentItem $items 'Artefact' }
        Write-Host $artifact.Label
        $destinations = @(Get-DeploymentEnvironments $inventory targets $config)
        if ($Targets) {
            $selected = @($destinations | Where-Object Alias -in $Targets)
            if ($selected.Count -ne $Targets.Count) { throw 'Cible inconnue, répétée ou inaccessible.' }
        } else { $selected = @(Select-DeploymentItem $destinations 'Cibles séparées par des virgules' -Multiple) }
        $template = Get-DeploymentTemplate $artifact
        Invoke-DeploymentTargets $selected $artifact $template $task
    } catch {
        if (!$interactive) { throw }
        Write-Warning $_
    }
} while ($interactive)
