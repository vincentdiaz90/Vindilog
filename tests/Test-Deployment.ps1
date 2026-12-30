#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = "$PSScriptRoot/../scripts"
. "$root/Deployment.ps1"
function Assert-Deployment($Value,$Description) {
    if (!$Value) { throw "Échec : $Description" }
}
function Assert-Refused($Operation,$Pattern) {
    try { & $Operation } catch {
        if ($_.Exception.Message -match $Pattern) { return }
        throw
    }
    throw "Refus attendu : $Pattern"
}
$config = Get-Content "$root/environments.json" -Raw | ConvertFrom-Json -AsHashtable
$inventory = @("*     Test Client 12345678-1234-1234-1234-123456789abc $($config.targets.test)/ org",
    "      Inconnu 12345678-1234-1234-1234-123456789abc https://unknown.crm5.dynamics.com/")
$targets = @(Get-DeploymentEnvironments $inventory targets $config)
Assert-Deployment ($targets.Count -eq 1 -and $targets[0].Alias -eq 'test') 'filtre des environnements'
$sources = @(Get-DeploymentEnvironments ($inventory + $inventory) sources $config)
Assert-Deployment ($sources.Count -eq 2 -and $sources[1].Url -eq 'https://unknown.crm5.dynamics.com') 'découverte dynamique et déduplication'
Assert-Deployment (@(Get-DeploymentEnvironments $inventory targets $config -ExcludeUrl $sources[0].Url).Count -eq 0) 'exclusion de la source'
Assert-Refused { & "$root/Select-Environment.ps1" sources 'https://org.crm.dynamics.com.example.org' Lab } 'non autorise'
& {
    $repo = 'example/project'
    function Invoke-GitHub {
        if ($args[1] -like '*/artifacts?*') {
            return '[{"artifacts":[{"created_at":"2026-01-01T00:00:00Z","name":"Lab-managed-1.0.0.2-5-1-from-unknown.crm5.dynamics.com","workflow_run":{"id":1,"head_branch":"main","head_sha":"abc"}},{"created_at":"2026-01-01T00:00:00Z","name":"Lab-managed-1.0.0.2-4-1","workflow_run":{"id":1,"head_branch":"main","head_sha":"abc"}}]}]'
        }
        if ($args[1] -like '*/workflows/*') { return 7 }
        return '{"workflow_id":7,"event":"workflow_dispatch","conclusion":"success","head_branch":"main","head_repository":{"full_name":"example/project"},"head_sha":"abc"}'
    }
    $items = @(Get-DeploymentArtifacts)
    Assert-Deployment ($items.Count -eq 2 -and $items[0].SourceUrl -eq $sources[1].Url -and !$items[1].SourceUrl) 'provenance et anciens artefacts'
}
& {
    $new = @{Solution='Lab'; Id=50; CreatedAt=5; Label='Lab #50'}
    function Get-DeploymentArtifacts {
        $new
        @{Solution='Other'; Id=20; CreatedAt=2}
        @{Solution='Lab'; Id=60; CreatedAt=6}
        @{Solution='Lab'; Id=30; CreatedAt=3; Label='Lab #30'}
        @{Solution='Lab'; Id=40; CreatedAt=4; Label='Lab #40'}
    }
    $answers = [Collections.Generic.Queue[string]]::new()
    function Read-Host { $answers.Dequeue() }
    foreach ($reply in '', 'o', 'n', '2', '0') { $answers.Enqueue($reply) }
    Assert-Deployment ((Select-ExportArtifact $new).Id -eq 50) 'Entrée conserve le nouvel artefact'
    Assert-Deployment ((Select-ExportArtifact $new).Id -eq 50) 'confirmation explicite'
    Assert-Deployment ((Select-ExportArtifact $new).Id -eq 30) 'sélection du deuxième export précédent'
    Assert-Deployment ($null -eq (Select-ExportArtifact $new)) 'annulation'
    function Get-DeploymentArtifacts { $new }
    $answers.Enqueue('N')
    $answers.Enqueue('0')
    Assert-Deployment ($null -eq (Select-ExportArtifact $new)) 'aucun historique sans choix implicite'
}
$solutions = @(Get-DeploymentSolutions @('Default Solution par défaut 1.0 False','Lab Solution de test 1.0.0.2 False','CRM Mon CRM 2.0.0.0 True'))
Assert-Deployment ($solutions.Count -eq 2 -and $solutions[1].Managed -and !$solutions[0].Managed) 'lecture PAC'
$lines = @('abc Mon compte /providers/Microsoft.PowerApps/apis/shared_mail Connected','def Autre shared_mail Error','ghi Un autre shared_other Connected')
$connections = @(Get-ConnectorChoices $lines 'shared_mail')
Assert-Deployment ($connections.Count -eq 1 -and $connections[0].Id -eq 'abc') 'correspondance connecteurs'
function Read-Host { if ('-AsSecureString' -in $args) { return ConvertTo-SecureString 'O' -AsPlainText -Force }; 'O' }
function Invoke-PowerPlatform { if ($args[0] -eq 'connection') { $lines } }
function Invoke-GitHub {
    if ($args[0] -eq 'workflow') { return 'https://github.com/example/project/actions/runs/123' }
    if ($args[0] -eq 'run') { Assert-Deployment ($args[6] -eq 'status,conclusion,jobs') 'format GitHub CLI'; return '{"status":"completed","conclusion":"success","jobs":[]}' }
}
$repo='example/project'
Assert-Deployment ((Start-DeploymentRun export-vindilog.yml @{solution='Lab'}) -eq 123) 'suivi du run'
$artifact = @{Solution='Lab';Version='1.0.0.2';Id=42}
$settings = @{ConnectionReferences=@(@{LogicalName='Mail';ConnectorId='shared_mail'});EnvironmentVariables=@(@{SchemaName='Message'})}
$gh = { $script:saved = $input | Out-String | ConvertFrom-Json; $global:LASTEXITCODE=0 }
$mode = Set-DeploymentParameters $targets[0] $artifact $settings -Configure
Assert-Deployment ($mode -eq 'required' -and $saved.ConnectionReferences[0].ConnectionId -eq 'abc' -and $saved.EnvironmentVariables[0].Value -eq 'O') 'paramètres générés'
Assert-Deployment (!$settings.ConnectionReferences[0].ConnectionId) 'isolation des paramètres'
$visited = [Collections.Generic.List[string]]::new()
function Start-DeploymentRun($Workflow,$Fields) {
    $visited.Add($Fields.target)
    if ($Fields.target -eq 'first') { throw 'Échec simulé' }
    123
}
$pair = @(@{Alias='first'},@{Alias='second'})
Assert-Refused { Invoke-DeploymentTargets $pair $artifact @{} Deploy } 'Échec sur first'
Assert-Deployment (($visited -join ',') -eq 'first,second') 'poursuite sur la seconde cible'
Invoke-DeploymentTargets $pair $artifact @{} Inspect
Assert-Deployment ($visited.Count -eq 2) 'diagnostic sans import'
function az { $global:LASTEXITCODE=0; 'dummy' }
function Invoke-RestMethod { @{value=$rows} }
$verify = "$root/Test-InstalledSolution.ps1"
$rows = @()
& $verify $config.targets.test Lab 1.0.0.2 -BeforeImport
$rows = @(@{uniquename='Lab';version='1.0.0.2';ismanaged=$true})
& $verify $config.targets.test Lab 1.0.0.2
Assert-Refused { & $verify $config.targets.test Lab 1.0.0.1 -BeforeImport } 'récente'
Assert-Refused { & $verify $config.targets.test Lab 1.0.0.2 -BeforeImport } 'identique'
$rows[0].ismanaged=$false
Assert-Refused { & $verify $config.targets.test Lab 1.0.0.2 } 'incompatible'
Write-Host 'Tests du menu et des contrôles Dataverse réussis.'
$calc = "$root/Get-ExportVersion.ps1"
Assert-Deployment ((& $calc 1.0.0.15 @()) -eq [version]'1.0.0.15') 'première installation'
Assert-Deployment ((& $calc 1.0.0.15 @('1.0.0.14')) -eq [version]'1.0.0.15') 'source en avance'
Assert-Deployment ((& $calc 1.0.0.15 @('1.0.0.15')) -eq [version]'1.0.0.16') 'égalité'
Assert-Deployment ((& $calc 1.0.0.0 @('1.0.0.9','2.0.0.10','2.0.0.9')) -eq [version]'2.0.0.11') 'maximum numérique'
Assert-Refused { & $calc 1.0.0.1 @('1.0') } 'invalide'
& {
    $state = @{writes=0;version='1.0.0.0';target='1.0.0.1'}
    $dev = 'https://source.crm.dynamics.com'
    function Invoke-RestMethod {
        param($Uri,$Method,$Body,$Headers,$MaximumRedirection,$TimeoutSec,$ContentType)
        if ($Method -eq 'Patch') {
            if (!$Uri.StartsWith("$dev/") -or $Headers['If-Match'] -ne 'etag') { throw 'Mauvaise écriture' }
            $state.writes++
            $state.version = ($Body | ConvertFrom-Json).version
            return
        }
        if ($Uri.StartsWith("$dev/")) {
            return @{value=@(@{solutionid=[guid]::Empty;uniquename='Lab';version=$state.version;ismanaged=$false;'@odata.etag'='etag'})}
        }
        if (!$state.target) { return @{value=@()} }
        @{value=@(@{uniquename='Lab';version=$state.target;ismanaged=$true})}
    }
    $plan = "$root/Set-ExportVersion.ps1"
    & $plan $dev Lab test -Preview
    Assert-Refused { & $plan $dev Lab test -ExpectedVersion '1.0.0.1' } 'retard'
    $state.version = '1.0.0.1'
    Assert-Refused { & $plan $dev Lab test -ExpectedVersion '1.0.0.1' } 'confirmation'
    Assert-Deployment ($state.writes -eq 0) 'simulation et refus sans écriture'
    & $plan $dev Lab test -ExpectedVersion '1.0.0.2'
    & $plan $dev Lab test
    $state.target = $null
    & $plan $dev Lab test
    Assert-Deployment ($state.writes -eq 1 -and $state.version -eq '1.0.0.2') 'mise à jour source unique'
}
Write-Host 'Tests de version réussis.'
