#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$data = Get-Content "$PSScriptRoot/environments.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$targets = [hashtable]::new([StringComparer]::Ordinal)
foreach ($entry in $data.targets.PSObject.Properties) {
    $targets.Add($entry.Name,$entry.Value)
}
@{ targets = $targets }
