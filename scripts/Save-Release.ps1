#requires -Version 5.1
param(
    [Parameter(Mandatory)][long]$ArtifactId,
    [Parameter(Mandatory)][ValidatePattern('\A[\w.-]+/[\w.-]+\z')][string]$Repository,
    [string]$Directory = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Vindilog-Sauvegardes/Artefacts')
)
$ErrorActionPreference='Stop'
$gh = (Get-Command gh -ErrorAction SilentlyContinue).Source
if (!$gh) { $gh = "$env:ProgramFiles/GitHub CLI/gh.exe" }
$endpoint = "repos/$Repository/actions"
function Read-Metadata($suffix) {
    $json = & $gh api "$endpoint/$suffix"
    if ($LASTEXITCODE) { throw 'Lecture GitHub impossible.' }
    $json | Out-String | ConvertFrom-Json
}
$a = Read-Metadata "artifacts/$ArtifactId"
if ($a.expired -or $a.digest -notmatch '^sha256:[a-f0-9]{64}$' -or
    $a.name -cnotmatch '^([a-zA-Z0-9_]+)-managed-\d+\.\d+\.\d+\.\d+-\d+-\d+(-from-[a-z0-9.-]+)?$') {
    throw 'Paquet indisponible ou empreinte absente.'
}
$solution = $Matches[1]
$run = Read-Metadata "runs/$($a.workflow_run.id)"
$workflow = Read-Metadata 'workflows/export-vindilog.yml'
if ($run.conclusion -ne 'success' -or $run.workflow_id -ne $workflow.id -or $run.head_branch -ne 'main' -or
    $run.head_repository.full_name -ne $Repository -or $run.head_sha -ne $a.workflow_run.head_sha -or $run.event -ne 'workflow_dispatch') {
    throw 'Provenance non reconnue.'
}
$null = New-Item -ItemType Directory -Force $Directory
$path = Join-Path $Directory "$ArtifactId.zip"
if (!(Test-Path -LiteralPath $path)) {
    # En 5.1 une redirection PowerShell convertirait le ZIP en texte.
    $tmp = "$path.$([guid]::NewGuid()).tmp"
    $process = [Diagnostics.Process]::new()
    $process.StartInfo.FileName = $gh
    $process.StartInfo.Arguments = "api $endpoint/artifacts/$ArtifactId/zip"
    $process.StartInfo.UseShellExecute = $false
    $process.StartInfo.RedirectStandardOutput = $true
    $process.StartInfo.CreateNoWindow = $true
    try {
        $null = $process.Start()
        $outStream = [IO.File]::Create($tmp)
        try { $process.StandardOutput.BaseStream.CopyTo($outStream) } finally { $outStream.Dispose() }
        $process.WaitForExit()
        if ($process.ExitCode -or "sha256:$((Get-FileHash -LiteralPath $tmp).Hash)" -ne $a.digest) { throw 'Téléchargement invalide.' }
        [IO.File]::Move($tmp,$path)
    } finally { $process.Dispose(); [IO.File]::Delete($tmp) }
}
if ("sha256:$((Get-FileHash -LiteralPath $path).Hash)" -ne $a.digest) { throw 'Copie locale altérée. Fichier conservé pour examen.' }
if ($PSVersionTable.PSEdition -eq 'Desktop') { Add-Type -AssemblyName System.IO.Compression.FileSystem }
$zip=[IO.Compression.ZipFile]::OpenRead($path)
try {
    if ($zip.Entries.Count -ne 1 -or $zip.Entries[0].FullName -cne "$($solution)_managed.zip") { throw 'Contenu invalide.' }
    $stream=$zip.Entries[0].Open()
    try { $inner=(Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
} finally { $zip.Dispose() }
@{repository=$Repository;artifactId=$ArtifactId;name=$a.name;run=$run.id;commit=$run.head_sha
  digest=$a.digest;packageSHA256=$inner;created=$a.created_at} | ConvertTo-Json |
    Set-Content -Encoding UTF8 -LiteralPath (Join-Path $Directory "$ArtifactId.json")
Write-Host "Archive locale vérifiée : $path"
