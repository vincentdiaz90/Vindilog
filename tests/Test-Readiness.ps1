#requires -Version 5.1
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../scripts/Deployment.ps1"
function Assert-Plan($Ok,$Reason) { if (!$Ok) { throw $Reason } }
function Expect-Block($Operation,$Pattern) {
    try { & $Operation } catch { if ($_.Exception.Message -match $Pattern) { return }; throw }
    throw "Refus attendu pour $Pattern"
}
function Read-Host { throw 'Entrée interactive inattendue' }
$dst = @{Alias='test';Url='https://example.crm.dynamics.com'}
$sample = '{"ConnectionReferences":[{"LogicalName":"One","ConnectorId":"shared_mail"},{"LogicalName":"Two","ConnectorId":"shared_mail"},{"LogicalName":"Three","ConnectorId":"shared_api"}]}' | ConvertFrom-Json
$state = @{calls=0; creates=0; rows=@('id1 Service shared_mail Connected','id2 Autre shared_mail Error','id3 Service shared_api Connecté')}
function Invoke-PowerPlatform {
    if ($args[1] -eq 'create') { $state.creates++; return }
    if ($args[1] -ne 'list') { throw 'Commande inattendue' }
    $state.calls++
    $state.rows
}
$plan = Resolve-ConnectionReferences $sample $dst Demo @{}
Assert-Plan ($plan.Ready -and $state.calls -eq 1 -and $plan.Bindings.Count -eq 3) 'Un inventaire pour trois références'
$generated = New-DeploymentSettings $plan
Assert-Plan ($generated.ConnectionReferences[1].ConnectionId -eq 'id1' -and $generated.EnvironmentVariables.Count -eq 0) 'Réutilisation et conservation des variables'
Assert-Plan (!$sample.ConnectionReferences[0].ConnectionId) 'Le modèle source doit rester intact'
$state.rows += 'id4 Autre shared_mail Connected'
$plan = Resolve-ConnectionReferences $sample $dst Demo @{}
Assert-Plan (!$plan.Ready -and $plan.Issues.Count -eq 2) 'Ambiguïtés non signalées'
Expect-Block { New-DeploymentSettings $plan } 'incomplètes'
$rules = Get-ConnectionRules '{"shared_mail":"id4","Demo.One":"id1"}'
$plan = Resolve-ConnectionReferences $sample $dst Demo $rules
Assert-Plan ($plan.Ready -and ($plan.Bindings.ConnectionId -join ',') -eq 'id1,id4,id3') 'Priorité par solution'
$plan = Resolve-ConnectionReferences $sample $dst Autre $rules
Assert-Plan ($plan.Bindings[0].ConnectionId -eq 'id4') 'Isolation par solution'
$rules.shared_mail = 'id2'
$plan = Resolve-ConnectionReferences $sample $dst Demo $rules
Assert-Plan (!$plan.Ready -and $plan.Missing.Count -eq 0) 'Ne pas remplacer une connexion imposée inactive'
$state.rows = @()
$plan = Resolve-ConnectionReferences $sample $dst Demo @{}
Assert-Plan (!$plan.Ready -and $plan.Missing.Count -eq 2 -and $plan.Issues.Count -eq 3) 'Liste complète des connexions absentes'
$plan = Resolve-ConnectionReferences @{} $dst Demo @{}
Assert-Plan ($plan.Ready -and !$plan.Total) 'Aucune référence'
Expect-Block { Get-ConnectionRules 'bad json' } 'invalides'
Expect-Block { Get-ConnectionRules '{"shared_mail":true}' } 'invalide'
$oldApp=$env:APP_ID
$oldTenant=$env:TENANT_ID
try {
    $env:APP_ID=[guid]::NewGuid().ToString()
    $env:TENANT_ID=[guid]::NewGuid().ToString()
    $cfg=@{url=$dst.Url;tenantId=$env:TENANT_ID;applicationId=$env:APP_ID;clientSecret='fictif'}
    Expect-Block { New-DataverseRuntimeConnection $dst ($cfg | ConvertTo-Json) } 'dédié'
    $cfg.applicationId=[guid]::NewGuid().ToString()
    New-DataverseRuntimeConnection $dst ($cfg | ConvertTo-Json)
    Assert-Plan ($state.creates -eq 1) 'Création simulée unique'
} finally {
    $env:APP_ID=$oldApp
    $env:TENANT_ID=$oldTenant
}
$yaml = Get-Content "$PSScriptRoot/../.github/workflows/deploy-test.yml" -Raw -Encoding UTF8
foreach ($step in 'Importer la solution','Enregistrer la preuve technique','Publier la preuve de déploiement') {
    Assert-Plan ($yaml -match ("- name: "+$step+"\r?\n +if: .*!inputs.verify_only && !inputs.preflight_only")) "Protection absente pour $step"
}
Write-Host 'Préparation des connexions OK'
