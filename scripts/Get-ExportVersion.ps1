#requires -Version 5.1
param(
    [Parameter(Mandatory)][version]$SourceVersion,
    [version[]]$TargetVersions = @()
)
$ErrorActionPreference = 'Stop'
if ($SourceVersion.Revision -lt 0) { throw 'Version source attendue sur quatre nombres.' }
$highest = $null
foreach ($target in $TargetVersions) {
    if (!$target -or $target.Revision -lt 0) { throw 'Version cible invalide.' }
    if (!$highest -or $target -gt $highest) { $highest = $target }
}
if (!$highest -or $SourceVersion -gt $highest) { return $SourceVersion }
if ($highest.Revision -eq [int]::MaxValue) { throw 'Révision maximale atteinte.' }
[version]::new($highest.Major, $highest.Minor, $highest.Build, ($highest.Revision + 1))
