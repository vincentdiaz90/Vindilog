#requires -Version 7.4
# Le digest GitHub concerne le conteneur externe, pas le ZIP Dataverse.
function Read-ReleaseApi([string]$Path) {
    $json = gh api "repos/$env:GITHUB_REPOSITORY/actions/$Path"
    if ($LASTEXITCODE) { throw "Échec de lecture GitHub : $Path" }
    $json | Out-String | ConvertFrom-Json
}

function Expand-VerifiedFile($Id, $Digest, $Name, $OutputPath) {
    if ("$Id" -notmatch '^[1-9]\d*$' -or $Digest -notmatch '^sha256:[0-9a-f]{64}$') { throw 'Identifiant ou empreinte GitHub absent.' }
    $tmp = [IO.Path]::GetTempFileName()
    try {
        gh api "repos/$env:GITHUB_REPOSITORY/actions/artifacts/$Id/zip" > $tmp
        if ($LASTEXITCODE -or "sha256:$((Get-FileHash -LiteralPath $tmp).Hash)" -ne $Digest) {
            throw "Intégrité GitHub non vérifiée pour $Id."
        }
        $zip = [IO.Compression.ZipFile]::OpenRead($tmp)
        try {
            if ($zip.Entries.Count -ne 1 -or $zip.Entries[0].FullName -cne $Name) { throw 'Conteneur inattendu.' }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.Entries[0], $OutputPath, $false)
        } finally { $zip.Dispose() }
    } finally { [IO.File]::Delete($tmp) }
}

function Get-PackageContentId([string]$Path) {
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
    try {
        $files = [Collections.Generic.SortedDictionary[string,string]]::new([StringComparer]::Ordinal)
        foreach ($entry in $archive.Entries) {
            if (!$entry.Name) { continue }
            $stream = $entry.Open()
            try { $files.Add($entry.FullName, (Get-FileHash -InputStream $stream).Hash) }
            finally { $stream.Dispose() }
        }
        $json = ConvertTo-Json -InputObject $files -Compress
        [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($json)))
    } finally { $archive.Dispose() }
}

function Get-ReleaseDecision([version]$Source, [version]$Planned, $Latest, [string]$ContentId) {
    if ($Latest -and [version]$Latest.Version -gt $Source) { throw 'Source derrière le dernier artefact. Réconcilier les sources avant tout export.' }
    if ($Latest -and [version]$Latest.Version -eq $Source) {
        if ($Latest.ContentId -eq $ContentId) { return @{Reuse=$Latest.Id;Version=$Source} }
        if ($Planned -le $Source) { throw 'Version déjà publiée avec un autre contenu. Incrémenter la source après revue.' }
    }
    @{Reuse=0;Version=$Planned}
}

function Test-ReleaseRun($Artifact, $WorkflowId) {
    $run = Read-ReleaseApi "runs/$($Artifact.workflow_run.id)"
    $run.workflow_id -eq $WorkflowId -and $run.conclusion -eq 'success' -and
        $run.head_branch -ceq 'main' -and $run.event -eq 'workflow_dispatch' -and
        $run.head_repository.full_name -eq $env:GITHUB_REPOSITORY -and $run.head_sha -eq $Artifact.workflow_run.head_sha
}

function Get-LatestRelease($Solution,$HostName) {
    $workflow = Read-ReleaseApi 'workflows/export-vindilog.yml'
    $list = gh api "repos/$env:GITHUB_REPOSITORY/actions/artifacts?per_page=100" --paginate --slurp
    if ($LASTEXITCODE) { throw 'Historique des artefacts indisponible.' }
    $candidates = foreach ($page in ($list | Out-String | ConvertFrom-Json)) {
        foreach ($a in $page.artifacts) {
            if (!$a.expired -and $a.name -cmatch "^$Solution-managed-(\d+\.\d+\.\d+\.\d+)-\d+-\d+-from-$([regex]::Escape($HostName))$") {
                [pscustomobject]@{Version=[version]$Matches[1];Id=$a.id;Metadata=$a}
            }
        }
    }
    foreach ($candidate in ($candidates | Sort-Object Version,Id -Descending)) {
        $a = $candidate.Metadata
        if (!(Test-ReleaseRun $a $workflow.id)) { continue }
        $path = Join-Path $env:RUNNER_TEMP "previous-$($a.id).zip"
        Expand-VerifiedFile $a.id $a.digest "$($Solution)_managed.zip" $path
        return @{Id=$a.id;Version=$candidate.Version;ContentId=Get-PackageContentId $path}
    }
}
