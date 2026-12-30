#requires -Version 7.4
$ErrorActionPreference='Stop'
. "$PSScriptRoot/../scripts/Release.ps1"
function Assert-ReleaseDenied($Action, $Message) {
    try { & $Action } catch {
        if ($_.Exception.Message -match $Message) { return }
        throw
    }
    throw "Refus attendu : $Message"
}
$a = @{Version='1.0.0.15';Id=123;ContentId='abc'}
if ((Get-ReleaseDecision 1.0.0.15 1.0.0.16 $a 'abc').Reuse -ne 123) { throw 'Doublon' }
if ((Get-ReleaseDecision 1.0.0.15 1.0.0.16 $a 'xyz').Reuse) { throw 'Contenu différent' }
Assert-ReleaseDenied { Get-ReleaseDecision 1.0.0.14 1.0.0.16 $a 'xyz' } 'derrière'
Assert-ReleaseDenied { Get-ReleaseDecision 1.0.0.15 1.0.0.15 $a 'xyz' } 'déjà publiée'
function New-TestPackage($Names,$Content) {
    $temp = [IO.Path]::GetTempFileName()
    $zip = [IO.Compression.ZipFile]::Open($temp,'Update')
    try {
        foreach ($name in $Names) {
            $writer = [IO.StreamWriter]::new($zip.CreateEntry($name).Open())
            $writer.Write("$name-$Content")
            $writer.Dispose()
        }
    } finally { $zip.Dispose() }
    try { Get-PackageContentId $temp } finally { [IO.File]::Delete($temp) }
}
$hash = New-TestPackage @('solution.xml','customizations.xml') 'v1'
if ($hash -ne (New-TestPackage @('customizations.xml','solution.xml') 'v1')) { throw 'Ordre ZIP' }
if ($hash -eq (New-TestPackage @('solution.xml','customizations.xml') 'v2')) { throw 'Modification invisible' }
Write-Host 'Contrôles des versions et du contenu OK'
