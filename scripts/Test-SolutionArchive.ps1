#requires -Version 7.0
<#
.SYNOPSIS
Controle le package gere et lit sa version avant stockage dans GitHub.
Controle conservateur du manifeste, PAS une simulation de l'import Dataverse.
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][string]$SolutionName
)

$ErrorActionPreference = 'Stop'

# Ouvre le ZIP en lecture seule. Le package exporte n'est jamais modifie.
$zip = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)

try {
    $entry = $zip.GetEntry('solution.xml')
    if ($null -eq $entry) {
        throw 'Le fichier solution.xml est absent de l archive.'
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

    # Controle independant du premier script : examine les dependances declarees
    # dans le ZIP reel, apres export. Pour ce projet autonome, toute dependance
    # restante bloque le stockage. Ne jamais supprimer les balises XML.
    $missing = @($document.SelectNodes("//*[local-name()='MissingDependencies']/*[local-name()='MissingDependency']"))
    if ($missing.Count -gt 0) {
        foreach ($dependency in $missing) {
            $required = $dependency.SelectSingleNode("*[local-name()='Required']")
            $dependent = $dependency.SelectSingleNode("*[local-name()='Dependent']")
            if ($null -ne $required) {
                $requiredName = $required.GetAttribute('schemaName')
                if (-not $requiredName) { $requiredName = $required.GetAttribute('displayName') }
                $base = $required.GetAttribute('solution')
                $type = $required.GetAttribute('type')
                $dependentName = if ($null -ne $dependent) { $dependent.GetAttribute('displayName') } else { '?' }
                Write-Host "Dependance : $requiredName (type=$type, solution=$base) ; utilise par $dependentName"
            }
            else {
                Write-Host 'Dependance non interpretable dans le manifeste.'
            }
        }
        throw "$($missing.Count) relation(s) de dependance manquante(s) dans l'archive. Stockage bloque."
    }

    $solutionVersion = $version.InnerText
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
