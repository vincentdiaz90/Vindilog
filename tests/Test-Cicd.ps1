#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = "$PSScriptRoot/../scripts"
$archive = [IO.Path]::GetTempFileName()
$output = $env:GITHUB_OUTPUT
$env:GITHUB_OUTPUT = $null
function az { $script:LASTEXITCODE = 0; 'dummy' }
function Invoke-RestMethod {
    param($Uri,$Headers,$MaximumRedirection,$TimeoutSec)
    if ([uri]::UnescapeDataString($Uri) -notlike "*uniquename eq 'Example' and ismanaged eq true*") { throw "Requete inattendue $Uri" }
    $counter.calls++
    @{value = @(if ($installed) { @{version=$installed} })}
}
function Assert-Rejected($Action,$Pattern) {
    try { & $Action } catch {
        if ($_.Exception.Message -match $Pattern) { return }
        throw
    }
    throw "Echec attendu : $Pattern"
}
function Write-TestArchive([string[]]$Dependencies, $Managed=1) {
    $xml = foreach ($dep in $Dependencies) { "<MissingDependency><Required solution='$dep'/></MissingDependency>" }
    [IO.File]::WriteAllBytes($archive,[byte[]]@())
    $zip = [IO.Compression.ZipFile]::Open($archive,'Update')
    try {
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('solution.xml').Open())
        $writer.Write("<ImportExportXml><SolutionManifest><UniqueName>Demo</UniqueName><Managed>$Managed</Managed><Version>1.0.0.0</Version><MissingDependencies>$xml</MissingDependencies></SolutionManifest></ImportExportXml>")
        $writer.Dispose()
    } finally { $zip.Dispose() }
}
try {
    $check = "$root/Test-SolutionArchive.ps1"
    $select = "$root/Select-Environment.ps1"
    $target = & $select targets test Demo
    Assert-Rejected { & $select targets dev Demo } 'non autorise'
    Assert-Rejected { & $select sources test Demo } 'non autorise'
    Write-TestArchive @()
    & $check $archive Demo
    & $check $archive Demo -ExpectedVersion '1.0.0.0'
    Assert-Rejected { & $check $archive Demo -ExpectedVersion '1.0.0.1' } 'Version inattendue'
    Assert-Rejected { & $check $archive Other } 'correspond'
    Write-TestArchive @() 0
    Assert-Rejected { & $check $archive Demo } 'Managed'
    foreach ($dep in 'Active (1.0)','Demo (1.0)','Unknown','') {
        Write-TestArchive @($dep)
        Assert-Rejected { & $check $archive Demo } 'Dependance'
    }
    Write-TestArchive @('Example (2.10.0.0066)','Example (2.5)')
    $counter = @{calls=0}
    & $check $archive Demo
    if ($counter.calls) { throw 'Requete pendant export' }
    $installed = '2.10.0.66'
    & $check $archive Demo -TargetUrl $target
    if ($counter.calls -ne 1) { throw 'Nombre de requetes incorrect' }
    $installed = '2.9.0.70'
    Assert-Rejected { & $check $archive Demo -TargetUrl $target } 'obsolete'
    $installed = $null
    Assert-Rejected { & $check $archive Demo -TargetUrl $target } 'absent ou ambigu'
    Write-Host 'Tests CI/CD OK'
} finally {
    $env:GITHUB_OUTPUT = $output
    [IO.File]::Delete($archive)
}

# Simuler GitHub sans réseau ni jeton.
$ref = $env:GITHUB_REF
$sha = $env:GITHUB_SHA
try {
    $env:GITHUB_REF = 'refs/heads/main'
    $env:GITHUB_SHA = 'a' * 40
    $ci = "$root/Test-CommitCI.ps1"
    $run = @{head_sha=$env:GITHUB_SHA;status='completed';conclusion='success'}
    function gh {
        $script:LASTEXITCODE = 0
        @{workflow_runs=@($run)} | ConvertTo-Json -Depth 4
    }
    & $ci
    $run.status = 'in_progress'
    Assert-Rejected { & $ci } 'Attendre ou corriger'
    $run.status = 'completed'
    $run.conclusion = 'failure'
    Assert-Rejected { & $ci } 'Attendre ou corriger'
    $run.conclusion = 'success'
    $run.head_sha = 'b' * 40
    Assert-Rejected { & $ci } 'Attendre ou corriger'
    $env:GITHUB_REF = 'refs/heads/dev'
    Assert-Rejected { & $ci } 'Git invalide'
} finally {
    $env:GITHUB_REF = $ref
    $env:GITHUB_SHA = $sha
}
