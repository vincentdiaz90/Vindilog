#requires -Version 7.0
# La découverte PAC reste libre. L'autorisation du robot est distincte.
param([Parameter(Mandatory)][string]$SourceUrl)
$ErrorActionPreference = 'Stop'
$allowed = @($env:EXPORT_SOURCES -split '[,\r\n]' |
    ForEach-Object { $_.Trim().TrimEnd('/') } | Where-Object { $_ })
if (!$allowed.Count) { throw 'Configurer VINDILOG_EXPORT_SOURCES dans GitHub avant tout export.' }
foreach ($url in $allowed) {
    if ($url -notmatch '\Ahttps://[a-z0-9][a-z0-9-]*\.crm[0-9]*\.dynamics\.com\z') {
        throw 'URL invalide dans VINDILOG_EXPORT_SOURCES.'
    }
}
if ($SourceUrl -notin $allowed) { throw 'Source non autorisée pour le robot de livraison.' }
$config = & "$PSScriptRoot/Get-DeploymentConfig.ps1"
if ($SourceUrl -in $config.targets.Values) { throw 'Une destination ne peut pas être modifiée par le robot Dataverse.' }
Write-Host 'Source autorisée pour cet export.'
