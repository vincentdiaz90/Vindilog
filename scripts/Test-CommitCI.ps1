#requires -Version 7.4
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_REF -cne 'refs/heads/main' -or $env:GITHUB_SHA -cnotmatch '^[0-9a-f]{40}$') { throw 'Référence Git invalide.' }
$endpoint = "repos/$env:GITHUB_REPOSITORY/actions/workflows/ci.yml/runs?branch=main&event=push&head_sha=$env:GITHUB_SHA&per_page=1"
$json = gh api $endpoint
if ($LASTEXITCODE) { throw 'CI inaccessible.' }
$ci = ($json | Out-String | ConvertFrom-Json).workflow_runs | Select-Object -First 1
if (!$ci -or $ci.head_sha -cne $env:GITHUB_SHA -or $ci.conclusion -ne 'success' -or $ci.status -ne 'completed') {
    throw "Attendre ou corriger la CI de main pour $env:GITHUB_SHA."
}
Write-Host "CI validée pour ce commit : $($ci.html_url)"
