#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Menu','Export','Deploy','Both','History','Inspect','Configure','Promote','Archive','Sources','Preflight','Access')][string]$Action='Menu',
    [ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution,
    [string]$Source,
    [string[]]$Targets,
    [long]$ArtifactId,
    [guid]$ApplyAccessTo,
    [string]$LocalPackage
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
$config = & "$PSScriptRoot/Get-DeploymentConfig.ps1"
& $gh auth status --hostname github.com *> $null
if ($LASTEXITCODE) {
    if ($Action -eq 'Preflight') { throw 'Authentification GitHub requise.' }
    & $gh auth login --hostname github.com --web
    if ($LASTEXITCODE) { throw 'Authentification GitHub impossible.' }
}
$requestedId = $ArtifactId
$interactive = $Action -eq 'Menu'
do {
    try {
        $task = $Action
        if ($interactive) {
            Write-Host "`nPower Platform · $repo · main`n1. Exporter et créer un artefact`n2. Déployer un artefact`n3. Exporter puis choisir l’artefact à déployer`n4. Historique`n5. Diagnostic en lecture seule`n6. Configurer les connexions et variables`n7. Promouvoir un artefact validé`n8. Sauvegarder un artefact sur ce PC`n9. Extraire les sources pour revue Git`n10. Vérifier les paramètres sur GitHub sans importer`n11. Contrôler ou partager les connexions avec l’identité de déploiement`n0. Quitter"
            $answer = Read-Host 'Choix'
            if ($answer -eq '0') { break }
            $task = @{'1'='Export';'2'='Deploy';'3'='Both';'4'='History';'5'='Inspect';'6'='Configure';'7'='Promote';'8'='Archive';'9'='Sources';'10'='Preflight';'11'='Access'}[$answer]
            if (!$task) { throw 'Choix invalide.' }
        }
        if ($task -eq 'Preflight' -and !$interactive) {
            if (!$Solution -or !$requestedId -or !$Targets.Count) { throw 'Préciser -Solution, -Targets et -ArtifactId.' }
            foreach ($targetName in $Targets) {
                $null = & "$PSScriptRoot/Select-Environment.ps1" targets $targetName $Solution
                Start-DeploymentRun deploy-test.yml @{solution=$Solution;target=$targetName;artifact_id=$requestedId;preflight_only='true'}
            }
            continue
        }
        if ($task -eq 'History') {
            Invoke-GitHub run list -R $repo --branch main -L 15 --json 'displayTitle,createdAt,status,conclusion,url' |
                Out-String | ConvertFrom-Json | ForEach-Object { "$($_.createdAt) $($_.displayTitle) $($_.status) $($_.conclusion) $($_.url)" }
            continue
        }
        if ($task -eq 'Archive') {
            $id = $requestedId
            if (!$id) {
                $packages = @(Get-DeploymentArtifacts | Where-Object { !$Solution -or $_.Solution -ceq $Solution })
                $id = (Select-DeploymentItem $packages 'Artefact à sauvegarder').Id
            }
            if ($id) { & "$PSScriptRoot/Save-Release.ps1" -ArtifactId $id -Repository $repo }
            continue
        }
        if (!(Get-Command pac -ErrorAction SilentlyContinue)) { throw 'Installez Power Platform CLI.' }
        try { $inventory = Invoke-PowerPlatform env list } catch {
            if ((Read-Host 'Connexion PAC impossible. Ouvrir une authentification Microsoft ? (O/N)') -ne 'O') { throw }
            & pac auth create
            if ($LASTEXITCODE) { throw 'Connexion PAC annulée.' }
            $inventory = Invoke-PowerPlatform env list
        }
        if ($task -eq 'Access' -and $LocalPackage) {
            if (!$Solution -or $Targets.Count -ne 1 -or $requestedId -or $ApplyAccessTo) {
                throw 'Audit ZIP local uniquement avec -Solution et une cible sans ID artefact ni attribution.'
            }
            . "$PSScriptRoot/ConnectionAccess.ps1"
            $dest = @(Get-DeploymentEnvironments $inventory targets $config | Where-Object Alias -eq $Targets[0])
            if ($dest.Count -ne 1) { throw 'Cible absente ou ambiguë.' }
            & "$PSScriptRoot/Test-SolutionArchive.ps1" -Path $LocalPackage -SolutionName $Solution
            Invoke-ConnectionAccess (Get-RequiredConnections $LocalPackage) $dest[0] $Solution (Get-DeploymentClientId $dest[0].Alias)
            continue
        }
        $reuse = 0
        $ArtifactId = $requestedId
        $exportRun = 0
        if ($task -in 'Export','Both','Inspect','Sources') {
            $sources = @(Get-DeploymentEnvironments $inventory sources $config)
            if ($Source) {
                $found = @($sources | Where-Object { $_.Id -eq $Source -or $_.Url -eq $Source.TrimEnd('/') -or $_.Name -eq $Source })
                if ($found.Count -ne 1) { throw 'Source absente ou ambiguë. Utilisez son URL ou son identifiant PAC.' }
                $from = $found[0]
            } else { $from = Select-DeploymentItem $sources 'Source' }
            if (!$from) { throw 'Source inaccessible ou non autorisée.' }
            $available = @(Get-DeploymentSolutions (Invoke-PowerPlatform solution list --environment $from.Url) | Where-Object { !$_.Managed })
            if ($Solution) { $available = @($available | Where-Object Name -ceq $Solution) }
            if (!$available.Count) {
                Write-Host "Aucune solution personnalisée non gérée correspondant à la sélection dans $($from.Name)."
                if ($task -ne 'Inspect') { continue }
            }
            if ($task -eq 'Inspect') {
                $available.Label | Write-Host
            } else {
                $chosen = if ($Solution -and $available.Count -eq 1) { $available[0] } else { Select-DeploymentItem $available 'Solution non gérée' }
                if (!$chosen) { continue }
                if ($task -eq 'Sources') {
                    & "$PSScriptRoot/Export-SolutionSources.ps1" -Solution $chosen.Name -SourceUrl $from.Url
                    continue
                }
                $selected = @(Select-DeploymentTargets $inventory $config $Targets $from.Url)
                $versions = @()
                foreach ($destination in $selected) {
                    $installed = @(Get-DeploymentSolutions (Invoke-PowerPlatform solution list --environment $destination.Url) |
                        Where-Object Name -eq $chosen.Name)
                    if (!$installed.Count) { Write-Host "$($destination.Alias) : solution non détectée"; continue }
                    if ($installed.Count -ne 1 -or !$installed[0].Managed) { throw "Cible incompatible : $($destination.Alias)." }
                    $versions += [version]$installed[0].Version
                    Write-Host "$($destination.Alias) : $($installed[0].Version)"
                }
                if (@($versions | Where-Object { $_ -gt [version]$chosen.Version }).Count) {
                    throw 'Source en retard. Comparer et réconcilier les changements avant de publier.'
                }
                $planned = & "$PSScriptRoot/Get-ExportVersion.ps1" -SourceVersion $chosen.Version -TargetVersions $versions
                Write-Host "Version source $($chosen.Version) → version si le contenu a changé $planned"
                if ((Read-Host "Appliquer cette version dans $($from.Name), compléter les dépendances et exporter $($chosen.Name) ? (O/N)") -ne 'O') { continue }
                $exportRun = Start-DeploymentRun export-vindilog.yml @{
                    source=$from.Url; solution=$chosen.Name; targets=($selected.Alias -join ','); expected_version="$planned"
                }
                $reuse = Get-ReusedArtifactId $exportRun
                if ($reuse) {
                    Write-Host "Contenu inchangé. Artefact GitHub conservé : #$reuse"
                    $ArtifactId = $reuse
                    $exportRun = 0
                }
            }
        }
        Write-Host 'Recherche des exports réussis sur main…'
        $items = @(Get-DeploymentArtifacts $exportRun | Where-Object {
            (!$Solution -or $_.Solution -ceq $Solution) -and ($exportRun -or !$ArtifactId -or $_.Id -eq $ArtifactId)
        })
        if ($exportRun -or $ArtifactId) {
            if ($items.Count -ne 1) { throw 'Artefact absent ou ambigu.' }
            $artifact = $items[0]
            if ($exportRun -or $reuse) {
                if ($artifact.Solution -cne $chosen.Name) { throw 'Solution exportée inattendue.' }
                & "$PSScriptRoot/Save-Release.ps1" -ArtifactId $artifact.Id -Repository $repo
                if ($task -eq 'Export') { continue }
                $artifact = Select-ExportArtifact $artifact
                if (!$artifact) { Write-Host 'Déploiement annulé. L''artefact reste sur GitHub.'; continue }
            }
        } else { $artifact = Select-DeploymentItem $items 'Artefact' }
        Write-Host "Artefact sélectionné : $($artifact.Label)"
        if (!$exportRun -and !$reuse) {
            $selected = @(Select-DeploymentTargets $inventory $config $Targets $artifact.SourceUrl)
        } elseif ($artifact.SourceUrl -and $artifact.SourceUrl -in $selected.Url) {
            throw 'Une destination est la source de cet ancien artefact. Utilisez le choix 2 pour changer de destination.'
        }
        if ($reuse) { Write-Host 'Réutilisation sans nouvelle publication.' }
        if ($task -eq 'Promote' -and 'test' -in $selected.Alias) {
            throw 'TEST est la première étape. Configurez une destination supplémentaire avec un prédécesseur pour promouvoir.'
        }
        if ($task -eq 'Preflight') {
            foreach ($destination in $selected) {
                Start-DeploymentRun deploy-test.yml @{solution=$artifact.Solution;target=$destination.Alias;artifact_id=$artifact.Id;preflight_only='true'}
            }
            continue
        }
        $template = Get-DeploymentTemplate $artifact
        if ($task -eq 'Access') {
            . "$PSScriptRoot/ConnectionAccess.ps1"
            foreach ($destination in $selected) {
                $clientId = Get-DeploymentClientId $destination.Alias
                if ($ApplyAccessTo -and ($clientId -ne $ApplyAccessTo -or !$requestedId -or $Targets.Count -ne 1)) {
                    throw 'Préciser un artefact, une cible unique et son ID application de déploiement.'
                }
                Invoke-ConnectionAccess $template $destination $artifact.Solution $clientId -Prompt:$interactive -Apply:([bool]$ApplyAccessTo)
            }
            continue
        }
        Invoke-DeploymentTargets $selected $artifact $template $task
    } catch {
        if (!$interactive) { throw }
        Write-Warning $_
    }
} while ($interactive)
