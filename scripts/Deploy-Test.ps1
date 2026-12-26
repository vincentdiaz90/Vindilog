
$repo = "vincentdiaz90/Vindilog"

# Recuperer les artefacts via l'API GitHub
$json = gh api "repos/$repo/actions/artifacts?per_page=100" --paginate --slurp

if ($LASTEXITCODE -ne 0) {
    throw "Impossible de recuperer les artefacts GitHub."
}

$pages = $json | Out-String | ConvertFrom-Json

# Selectionner les artefacts Managed non expires
$artifacts = @(
    $pages |
    ForEach-Object { $_.artifacts } |
    Where-Object {
        -not $_.expired -and
        $_.name -like "Vindilog-ALM-Lab-managed-*"
    } |
    Sort-Object created_at -Descending
)

if ($artifacts.Count -eq 0) {
    Write-Host "Aucun artefact disponible."
    return
}

# Afficher le menu
Write-Host "`nArtefacts disponibles :`n"

for ($i = 0; $i -lt $artifacts.Count; $i++) {
    Write-Host "$($i + 1). $($artifacts[$i].name)"
}

# Demander la selection
$choice = Read-Host "`nChoisissez un artefact"
$index = 0

if (-not [int]::TryParse($choice, [ref]$index) -or
    $index -lt 1 -or
    $index -gt $artifacts.Count) {
    throw "Selection invalide."
}

$selected = $artifacts[$index - 1]

# Confirmer le deploiement
Write-Host "`nArtefact : $($selected.name)"
Write-Host "Destination : Vindilog -Test"

$confirmation = Read-Host "Confirmer le deploiement ? (O/N)"

if ($confirmation -ne "O") {
    return
}

# Declencher le workflow GitHub
gh workflow run deploy-test.yml `
    --repo $repo `
    --ref main `
    -f "artifact_id=$($selected.id)"

if ($LASTEXITCODE -ne 0) {
    throw " Impossible de declencher le workflow."
}

Write-Host "Demande de deploiement envoyee."
