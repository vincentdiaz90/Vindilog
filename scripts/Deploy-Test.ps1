#requires -Version 7.0
param(
    [switch]$Export,
    [ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution = 'VincentAiTest'
)
$ErrorActionPreference = 'Stop'
$repo = 'vincentdiaz90/Vindilog'
$config = Get-Content "$PSScriptRoot/environments.json" -Raw | ConvertFrom-Json -AsHashtable
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (!$gh) { $gh = "$env:ProgramFiles/GitHub CLI/gh.exe" }
& $gh auth status --hostname github.com *> $null
if ($LASTEXITCODE) {
    & $gh auth login --hostname github.com --web
    if ($LASTEXITCODE) { throw 'Connexion GitHub impossible.' }
}

function Select-ItemFromList($Items, $Prompt) {
    if (!$Items.Count) { throw "Aucun choix disponible : $Prompt" }
    for ($i=0; $i -lt $Items.Count; $i++) { Write-Host "$($i+1). $($Items[$i])" }
    $number = 0
    if (![int]::TryParse((Read-Host $Prompt), [ref]$number) -or $number -lt 1 -or $number -gt $Items.Count) {
        throw 'Selection invalide.'
    }
    $Items[$number-1]
}

if ($Export) {
    $source = Select-ItemFromList @($config.sources.Keys) 'Source'
    $url = & "$PSScriptRoot/Select-Environment.ps1" sources $source $Solution
    if ((Read-Host "Completer les dependances de $Solution dans $url et exporter (O/N)") -ne 'O') { return }
    & $gh workflow run export-vindilog.yml -R $repo --ref main -f "solution=$Solution" -f "source=$source"
    if ($LASTEXITCODE) { throw 'Declenchement impossible.' }
    return
}

$json = & $gh api "repos/$repo/actions/artifacts?per_page=100" --paginate --slurp
if ($LASTEXITCODE) { throw 'Lecture des artefacts impossible.' }
$artifacts = @(($json | Out-String | ConvertFrom-Json) | ForEach-Object { $_.artifacts } |
    Where-Object { !$_.expired -and $_.name -clike "$Solution-managed-*" -and $_.workflow_run.head_branch -eq 'main' } |
    Sort-Object created_at -Descending)
$labels = @($artifacts | ForEach-Object { "$($_.name) #$($_.id) $($_.created_at)" })
$label = Select-ItemFromList $labels 'Artefact'
$id = $artifacts[$labels.IndexOf($label)].id
Write-Host "Cibles autorisees : $($config.targets.Keys -join ', ')"
$targets = @((Read-Host 'Cibles separees par une virgule') -split ',' | ForEach-Object { $_.Trim() } | Sort-Object -Unique)
$urls = foreach ($target in $targets) {
    & "$PSScriptRoot/Select-Environment.ps1" targets $target $Solution
}
if ((Read-Host "Deployer $label vers $($urls -join ', ') (O/N)") -ne 'O') { return }
foreach ($target in $targets) {
    & $gh workflow run deploy-test.yml -R $repo --ref main -f "artifact_id=$id" -f "solution=$Solution" -f "target=$target"
    if ($LASTEXITCODE) { throw "Declenchement impossible pour $target." }
    Write-Host "Demande envoyee pour $target."
}
