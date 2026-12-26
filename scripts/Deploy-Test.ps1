#requires -Version 5.1
param([switch]$Export,[string]$Solution='VincentAiTest')
$action = if ($Export) { 'Export' } else { 'Deploy' }
& "$PSScriptRoot/Start-Deployment.ps1" -Action $action -Solution $Solution
