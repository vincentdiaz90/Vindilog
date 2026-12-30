#requires -Version 7.0
param(
    [Parameter(Mandatory)][ValidatePattern('\Ahttps://[a-z0-9-]+\.crm\d*\.dynamics\.com\z')][string]$Url,
    [Parameter(Mandatory)][ValidatePattern('\A[a-z0-9_]+\z')][string]$Solution,
    [Parameter(Mandatory)][version]$Version,
    [switch]$BeforeImport
)
$ErrorActionPreference = 'Stop'
$token = az account get-access-token --resource $Url --query accessToken -o tsv --only-show-errors
if ($LASTEXITCODE -or !$token) { throw 'Authentification Dataverse impossible.' }
if ($env:GITHUB_ACTIONS) { Write-Host "::add-mask::$token" }
$filter = [uri]::EscapeDataString("uniquename eq '$Solution'")
$uri = "$Url/api/data/v9.2/solutions?`$select=uniquename,ismanaged,version&`$filter=$filter"
for ($attempt=1; $attempt -le 6; $attempt++) {
    $response = Invoke-RestMethod -Uri $uri -Headers @{Authorization="Bearer $token"} -MaximumRedirection 0 -TimeoutSec 45
    if ($null -eq $response.value -or @($response.value).Count -gt 1) { throw 'Résultat Dataverse ambigu.' }
    if ($response.value.Count) {
        $item = $response.value[0]
        if ($item.uniquename -cne $Solution -or $item.ismanaged -ne $true) { throw 'Solution cible incompatible.' }
        $installed = [version]$item.version
        if ($installed -gt $Version) { throw "Version plus récente déjà installée ($installed)." }
        if ($installed -eq $Version) {
            if ($BeforeImport) { throw 'Version identique déjà installée. Un nouvel export est nécessaire.' }
            Write-Host "Solution Managed vérifiée : $Solution $Version"
            return
        }
    }
    if ($BeforeImport) { return }
    if ($attempt -lt 6) { Start-Sleep -Seconds 10 }
}
throw "Version Managed $Solution $Version introuvable après import."
