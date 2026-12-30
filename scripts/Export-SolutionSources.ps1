#requires -Version 5.1
param(
    [Parameter(Mandatory)][ValidatePattern('\A[A-Za-z0-9_]+\z')][string]$Solution,
    [Parameter(Mandatory)][string]$SourceUrl
)
$ErrorActionPreference = 'Stop'
$url = & "$PSScriptRoot/Select-Environment.ps1" sources $SourceUrl $Solution
$root = Join-Path ([Environment]::GetFolderPath('MyDocuments')) "Vindilog-Sauvegardes/Sources/$Solution"
$dir = Join-Path $root ([guid]::NewGuid().ToString())
$null = New-Item -ItemType Directory -Path $dir
$archive = Join-Path $dir 'source.zip'
$folder = Join-Path $dir 'src'
& pac solution export --environment $url --name $Solution --path $archive --managed false
if ($LASTEXITCODE) { throw 'Export non géré impossible.' }
& pac solution unpack --zipfile $archive --folder $folder --packagetype Unmanaged
if ($LASTEXITCODE) { throw 'Extraction impossible.' }
& pac solution pack --folder $folder --zipfile (Join-Path $dir 'reconstruit.zip') --packagetype Unmanaged
if ($LASTEXITCODE) { throw 'Reconstruction impossible.' }
Write-Host "Sources vérifiées dans $folder"
Write-Warning 'Examiner les différences et retirer les secrets et valeurs spécifiques avant toute copie vers Git.'
Write-Host "git diff --no-index -- solutions/$Solution `"$folder`""
