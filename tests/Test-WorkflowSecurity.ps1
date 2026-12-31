#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = "$PSScriptRoot/.."
$guard = "$root/scripts/Test-ExportSource.ps1"
function Assert-Denied($Url, $Pattern) {
    try { & $guard $Url } catch {
        if ($_.Exception.Message -match $Pattern) { return }
        throw
    }
    throw "Refus attendu pour $Url."
}

$previous = $env:EXPORT_SOURCES
try {
    $dev = 'https://example-dev.crm5.dynamics.com'
    $test = (& "$root/scripts/Get-DeploymentConfig.ps1").targets.test
    $env:EXPORT_SOURCES = ''
    Assert-Denied $dev 'Configurer'
    $env:EXPORT_SOURCES = "$dev/, $test"
    & $guard $dev
    Assert-Denied $test 'destination'
    Assert-Denied 'https://other.crm5.dynamics.com' 'non autorisée'
    $env:EXPORT_SOURCES = "$dev/path"
    Assert-Denied $dev 'URL invalide'
} finally { $env:EXPORT_SOURCES = $previous }

# Ces vérifications ciblent la convention de rédaction des workflows du dépôt.
function Test-ActionReference([string]$Line) {
    if ($Line -match '^\s*(?:-\s*)?uses:\s*' -and
        $Line -cnotmatch '^\s*(?:-\s*)?uses:\s+[\w.-]+/[\w./-]+@[a-f0-9]{40}\s*(?:#.*)?$') {
        throw "Action sans SHA complet : $Line"
    }
}
$refused = $false
try { Test-ActionReference '  - uses: actions/checkout@v4' } catch { $refused = $true }
if (!$refused) { throw 'Le contrôle doit refuser une référence mobile.' }
foreach ($file in Get-ChildItem "$root/.github/workflows" -File | Where-Object Extension -in '.yml','.yaml') {
    $yaml = Get-Content $file.FullName -Raw
    if ($file.Name -in 'export-vindilog.yml','test-dataverse-oidc.yml') {
        $job = if ($file.Name -eq 'test-dataverse-oidc.yml') { ($yaml -split '(?m)^  test-source:',2)[1] } else { $yaml }
        if ($job -notmatch '(?m)^    environment: vindilog-dev\s*$' -or
            $job -match 'vindilog-test|VINDILOG_SEPARATE_DEV' -or
            $job -notmatch 'vars\.DATAVERSE_APP_ID' -or
            $job -match '(?m)^\s+(?:app|client)-id:\s+(?!\$\{\{ vars\.DATAVERSE_APP_ID \}\}\s*$)') {
            throw "La source doit utiliser exclusivement la fédération vindilog-dev dans $file."
        }
    }
    foreach ($line in ($yaml -split '\r?\n')) { Test-ActionReference $line }
    if ($file.Name -eq 'ci.yml' -and $yaml -match 'id-token:|secrets\.|secrets\[|pull_request_target:') {
        throw 'La CI doit rester sans secret et sans OIDC.'
    }
    if ($yaml -match 'id-token:\s*write' -and
        ($yaml -notmatch "(?m)^\s*if: github\.ref == 'refs/heads/main'\s*$" -or
         $yaml -notmatch 'workflow_dispatch:' -or $yaml -match '(?m)^\s*(push|pull_request|pull_request_target):')) {
        throw "Déclenchement privilégié inattendu dans $file."
    }
    if ($file.Name -eq 'test-dataverse-oidc.yml' -and $yaml -match 'export-solution|import-solution|upload-artifact') {
        throw 'Le diagnostic OIDC doit rester en lecture seule.'
    }
    if ($file.Name -eq 'export-vindilog.yml' -and
        ($yaml.IndexOf('Test-ExportSource.ps1') -lt 0 -or $yaml.IndexOf('Test-ExportSource.ps1') -gt $yaml.IndexOf('azure/login@'))) {
        throw 'Vérifier la source avant la connexion Azure.'
    }
}
Write-Host 'Contrôles des sources et workflows réussis.'
