#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$data = Get-Content "$PSScriptRoot/environments.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$config = @{}
foreach ($group in 'sources','targets') {
    $config[$group] = [hashtable]::new([StringComparer]::Ordinal)
    foreach ($entry in $data.$group.PSObject.Properties) {
        $config[$group].Add($entry.Name,$entry.Value)
    }
}
$config
