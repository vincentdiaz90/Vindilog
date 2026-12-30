#requires -Version 5.1
<#
.SYNOPSIS
Controle le package gere et lit sa version avant stockage dans GitHub.
Controle conservateur du manifeste, PAS une simulation de l'import Dataverse.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][string]$SolutionName,
    [ValidatePattern('^https://[a-zA-Z0-9-]+\.crm[0-9]*\.dynamics\.com/?$')]
    [string]$TargetUrl,
    [version]$ExpectedVersion
)

$ErrorActionPreference = 'Stop'

if ($PSVersionTable.PSEdition -eq 'Desktop') { Add-Type -AssemblyName System.IO.Compression.FileSystem }

# Ouvre le ZIP en lecture seule. Le package exporte n'est jamais modifie.
$zip = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)

try {
    $entry = $zip.GetEntry('solution.xml')
    if ($null -eq $entry) {
        throw 'Le fichier solution.xml est absent ou duplique dans l archive.'
    }

    # Charge uniquement le manifeste, sans extraction sur le systeme de fichiers.
    # Interdit les DTD et les ressources XML externes.
    $stream = $entry.Open()
    try {
        $settings = [System.Xml.XmlReaderSettings]::new()
        $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $reader = [System.Xml.XmlReader]::Create($stream, $settings)
        try {
            $document = [System.Xml.XmlDocument]::new()
            $document.XmlResolver = $null
            $document.Load($reader)
        }
        finally {
            $reader.Dispose()
        }
    }
    finally {
        $stream.Dispose()
    }

    # Le bloc SolutionManifest decrit la solution, le type et sa version.
    $manifest = $document.SelectSingleNode("/*[local-name()='ImportExportXml']/*[local-name()='SolutionManifest']")
    if ($null -eq $manifest) {
        throw 'Manifeste de solution invalide.'
    }

    $name = $manifest.SelectSingleNode("*[local-name()='UniqueName']")
    $managed = $manifest.SelectSingleNode("*[local-name()='Managed']")
    $version = $manifest.SelectSingleNode("*[local-name()='Version']")

    if ($null -eq $name -or $name.InnerText -cne $SolutionName) {
        throw "L'archive ne correspond pas a la solution $SolutionName."
    }
    if ($null -eq $managed -or $managed.InnerText -ne '1') {
        throw "L'archive n'est pas un package Managed."
    }
    if ($null -eq $version -or $version.InnerText -notmatch '^\d+\.\d+\.\d+\.\d+$') {
        throw 'Version de solution invalide.'
    }

    # Les prerequis externes sont verifies sur la cible, sans modifier le ZIP.
    $requirements = @{}
    foreach ($dependency in $document.SelectNodes("//*[local-name()='MissingDependencies']/*[local-name()='MissingDependency']")) {
        $required = $dependency.SelectSingleNode("*[local-name()='Required']")
        if (!$required) { throw 'Dependance sans composant Required.' }
        $base = $required.GetAttribute('solution').Trim()
        if ($base -notmatch '^([A-Za-z0-9_]+) \((\d+\.\d+(?:\.\d+){0,2})\)$') {
            throw "Dependance non resolue ou sans version : '$base'."
        }
        $key = $Matches[1]
        $minimum = [version]$Matches[2]
        if ($key -in @('Active','Default',$SolutionName)) {
            throw "Dependance interne non resolue : $key."
        }
        if (!$requirements.ContainsKey($key) -or $minimum -gt $requirements[$key]) {
            $requirements[$key] = $minimum
        }
    }

    if ($TargetUrl -and $requirements.Count) {
        $TargetUrl = $TargetUrl.TrimEnd('/')
        $token = az account get-access-token --resource $TargetUrl --query accessToken -o tsv --only-show-errors
        if ($LASTEXITCODE -ne 0 -or !$token) { throw 'Authentification Dataverse impossible.' }
        if ($env:GITHUB_ACTIONS) { Write-Host "::add-mask::$token" }
    }
    foreach ($key in ($requirements.Keys | Sort-Object)) {
        $minimum = $requirements[$key]
        Write-Host "Prerequis : $key >= $minimum"
        if (!$TargetUrl) { continue }
        $filter = [uri]::EscapeDataString("uniquename eq '$key' and ismanaged eq true")
        $uri = "$TargetUrl/api/data/v9.2/solutions?`$select=version&`$filter=$filter"
        $response = Invoke-RestMethod -Uri $uri -Headers @{Authorization="Bearer $token"} -MaximumRedirection 0 -TimeoutSec 60
        if (!$response.value -or @($response.value).Count -ne 1) {
            throw "$key absent ou ambigu sur $TargetUrl."
        }
        $installed = [version]$response.value[0].version
        if ($installed -lt $minimum) { throw "$key obsolete : $installed < $minimum." }
        Write-Host "$key installe : $installed"
    }

    $solutionVersion = $version.InnerText
    if ($ExpectedVersion -and [version]$solutionVersion -ne $ExpectedVersion) {
        throw "Version inattendue dans le ZIP : $solutionVersion au lieu de $ExpectedVersion."
    }
    Write-Host "Archive validee : $SolutionName, $solutionVersion, Managed."

    # Transmet la version en sortie de l'etape GitHub, pour nommer l'artefact.
    # En local, cette variable n'existe pas : la version est simplement affichee.
    if ($env:GITHUB_OUTPUT) {
        Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "version=$solutionVersion" -Encoding utf8
    }
}
finally {
    # Ferme le ZIP meme si un des controles echoue.
    $zip.Dispose()
}
