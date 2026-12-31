#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = "$PSScriptRoot/../scripts"
$null = [scriptblock]::Create((Get-Content "$root/Start-Deployment.ps1" -Raw))
. "$root/Deployment.ps1"
$rows = @(Get-DeploymentSolutions @('Lab Mon exemple 1.0.0.15 False', 'Module Module 1.0.0.1 True'))
if ($rows.Count -ne 2 -or $rows[0].Managed -or !$rows[1].Managed) { throw 'Lecture PAC incompatible' }
if ((& "$root/Get-ExportVersion.ps1" 1.0.0.15 @('1.0.0.15')) -ne [version]'1.0.0.16') { throw 'Calcul incorrect' }
Write-Host 'Compatibilite du menu OK'
function Invoke-PowerPlatform { 'shared_cible bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb' }
$settings='{"ConnectionReferences":[{"ConnectorId":"shared_dev","CustomConnectorGuid":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"},{"ConnectorId":"shared_office365"}]}' | ConvertFrom-Json
Resolve-TargetConnectors $settings 'https://test.crm.dynamics.com'
if ($settings.ConnectionReferences[0].ConnectorId -notlike '*/shared_cible' -or $settings.ConnectionReferences[1].ConnectorId -ne 'shared_office365') {throw 'Erreur de correspondance PAC'}
