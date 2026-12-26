param(
    [Parameter(Mandatory)][ValidateSet('sources','targets')][string]$Group,
    [Parameter(Mandatory)][string]$AliasName,
    [Parameter(Mandatory)][ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution
)
$ErrorActionPreference = 'Stop'
if ($Group -eq 'sources') {
    $url = $AliasName.TrimEnd('/').ToLowerInvariant()
} else {
    $config = & "$PSScriptRoot/Get-DeploymentConfig.ps1"
    if ($AliasName -cnotmatch '\A[a-z][a-z0-9_]*\z') { throw 'Alias non autorise.' }
    $url = $config.targets[$AliasName]
}
if ($url -cnotmatch '\Ahttps://[a-z0-9][a-z0-9-]*\.crm[0-9]*\.dynamics\.com\z') {
    throw "Environnement invalide ou non autorise dans $Group."
}
if ($env:GITHUB_OUTPUT) {
    "url=$url","hostName=$(([uri]$url).Host)","solution=$Solution" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
}
$url
