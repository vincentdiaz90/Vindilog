param(
    [Parameter(Mandatory)][ValidateSet('sources','targets')][string]$Group,
    [Parameter(Mandatory)][string]$AliasName,
    [Parameter(Mandatory)][ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution
)
$ErrorActionPreference = 'Stop'
$config = Get-Content "$PSScriptRoot/environments.json" -Raw | ConvertFrom-Json -AsHashtable
$url = $config[$Group][$AliasName]
if ($AliasName -cnotmatch '\A[a-z][a-z0-9_]*\z' -or $url -cnotmatch '\Ahttps://[a-z0-9-]+\.crm[0-9]*\.dynamics\.com\z') {
    throw "Environnement invalide ou non autorise dans $Group."
}
if ($Group -eq 'targets' -and $url -in $config.sources.Values) { throw 'Cible identique a une source.' }
if ($env:GITHUB_OUTPUT) {
    "url=$url","solution=$Solution" | Add-Content -LiteralPath $env:GITHUB_OUTPUT
}
$url
