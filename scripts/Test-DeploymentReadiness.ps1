#requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9_]*$')][string]$Target,
    [Parameter(Mandatory)][ValidatePattern('^[a-z0-9_]+$')][string]$Solution,
    [Parameter(Mandatory)][long]$ArtifactId,
    [string]$OutputFile,
    [switch]$GitHubAuth,
    [switch]$ProvisionDataverse
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Deployment.ps1"
$url = & "$PSScriptRoot/Select-Environment.ps1" targets $Target $Solution
$config = & "$PSScriptRoot/Get-DeploymentConfig.ps1"
$destination = @{Alias=$Target;Url=$url}
if ($OutputFile -and (Test-Path -LiteralPath $OutputFile)) { throw 'Le fichier de destination existe déjà.' }
& "$PSScriptRoot/Test-SolutionArchive.ps1" $Path $Solution
$template = Get-RequiredConnections $Path
$rules = Get-ConnectionRules $env:VINDILOG_CONNECTIONS
if ($template.ConnectionReferences.Count) {
    if ($GitHubAuth) {
        if (!$env:GITHUB_ACTIONS -or !$env:APP_ID -or !$env:TENANT_ID) { throw 'Identité GitHub manquante.' }
        $null = Invoke-PowerPlatform auth create --githubFederated --tenant $env:TENANT_ID --applicationId $env:APP_ID --environment $url
    }
    try {
        $inventory = Invoke-PowerPlatform env list
        $dest = @(Get-DeploymentEnvironments $inventory targets $config | Where-Object Url -eq $url)
        if ($dest.Count -eq 1) { $destination.Id = $dest[0].Id }
    } catch { Write-Host 'Lien générique Power Apps utilisé.' }
}
$plan = Resolve-ConnectionReferences $template $destination $Solution $rules
Show-ConnectionPlan $plan $destination $ArtifactId
if ($ProvisionDataverse -and 'shared_commondataserviceforapps' -in $plan.Missing) {
    if (!$GitHubAuth -or !$OutputFile -or !$env:VINDILOG_DATAVERSE_RUNTIME) { throw 'Provisionnement Dataverse non configuré.' }
    New-DataverseRuntimeConnection $destination $env:VINDILOG_DATAVERSE_RUNTIME
    for ($i=0; $i -lt 3; $i++) {
        Start-Sleep -Seconds 5
        $plan = Resolve-ConnectionReferences $template $destination $Solution $rules
        if ('shared_commondataserviceforapps' -notin $plan.Missing) { break }
    }
    Show-ConnectionPlan $plan $destination $ArtifactId
}
if (!$plan.Ready) {
    if ($GitHubAuth -and $env:GITHUB_STEP_SUMMARY) {
        "### Connexions à vérifier · $Solution · $Target · artefact $ArtifactId" >> $env:GITHUB_STEP_SUMMARY
        foreach ($issue in $plan.Issues) { "- $issue" >> $env:GITHUB_STEP_SUMMARY }
        if ($destination.Id) { "[Connexions Power Apps](https://make.powerapps.com/environments/$($destination.Id)/connections)" >> $env:GITHUB_STEP_SUMMARY }
        "Relancer avec le même identifiant après autorisation ou correction des règles." >> $env:GITHUB_STEP_SUMMARY
    }
    throw 'Préparation incomplète. Aucun import lancé.'
}
# En mode automatique sans secret de solution, conserver les variables de la cible.
if ($plan.Total -and $OutputFile) {
    $json = New-DeploymentSettings $plan | ConvertTo-Json -Depth 12
    $stream = [IO.File]::Open($OutputFile,'CreateNew','Write','None')
    try { $stream.Write([Text.Encoding]::UTF8.GetBytes($json)) } finally { $stream.Dispose() }
    if ($GitHubAuth) { 'enabled=true','preserve=true' >> $env:GITHUB_OUTPUT }
}
