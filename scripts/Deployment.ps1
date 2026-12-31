# Fonctions communes au menu et aux tests hors ligne.
function Invoke-GitHub {
    $result = & $gh @args
    if ($LASTEXITCODE) { throw "GitHub CLI a échoué ($($args[0]) $($args[1])). Vérifiez vos droits." }
    $result
}

function Invoke-PowerPlatform {
    $result = & pac @args
    if ($LASTEXITCODE) { throw "PAC a échoué ($($args[0]) $($args[1])). Vérifiez le profil et les autorisations." }
    $result
}

function Select-DeploymentItem {
    param([array]$Items, [string]$Prompt, [switch]$Multiple)
    if (!$Items.Count) { throw "Aucun choix disponible pour $Prompt." }
    for ($i=0; $i -lt $Items.Count; $i++) { Write-Host "$($i+1). $($Items[$i].Label)" }
    $choices = (Read-Host "$Prompt (0 pour annuler)") -split ','
    if (!$Multiple -and $choices.Count -ne 1) { throw 'Choisissez une seule ligne.' }
    $seen = @{}
    foreach ($choice in $choices) {
        $number = 0
        if (![int]::TryParse($choice,[ref]$number) -or $number -lt 1 -or $number -gt $Items.Count) {
            throw 'Sélection annulée ou invalide.'
        }
        if (!$seen[$number]) { $seen[$number]=$true; $Items[$number-1] }
    }
}

function Get-DeploymentEnvironments($Lines, $Group, $Config, [string]$ExcludeUrl) {
    $seen = @{}
    foreach ($line in $Lines) {
        if ($line -notmatch '^\s*\*?\s*(.+?)\s+([\da-f-]{36})\s+(https://[a-z0-9][a-z0-9-]*\.crm\d*\.dynamics\.com)/?(?:\s|$)') { continue }
        $name,$id,$url = $Matches[1],$Matches[2],$Matches[3]
        if ($url -eq $ExcludeUrl -or $seen[$url]) { continue }
        $seen[$url] = $true
        if ($Group -eq 'sources') {
            $verified = & "$PSScriptRoot/Select-Environment.ps1" sources $url Check
            [pscustomobject]@{Label="$name  $verified"; Name=$name; Url=$verified; Id=$id}
            continue
        }
        foreach ($key in $Config[$Group].Keys) {
            if ($Config[$Group][$key] -ne $url) { continue }
            $verified = & "$PSScriptRoot/Select-Environment.ps1" -Group $Group -AliasName $key -Solution Check
            if ($verified -ne $url) { throw 'Configuration incohérente.' }
            [pscustomobject]@{Label="$name ($key)  $url"; Alias=$key; Url=$url; Id=$id}
        }
    }
}

function Select-DeploymentTargets($inventory, $config, $Targets, $SourceUrl) {
    $destinations = @(Get-DeploymentEnvironments $inventory targets $config -ExcludeUrl $SourceUrl)
    if (!$destinations.Count) { throw "Aucune destination autorisée distincte de la source sélectionnée." }
    if ($Targets) {
        $selected = @($destinations | Where-Object Alias -in $Targets)
        if ($selected.Count -ne $Targets.Count) { throw 'Cible inconnue, répétée ou inaccessible.' }
    } else { $selected = @(Select-DeploymentItem $destinations 'Numéro de destination (plusieurs numéros possibles, séparés par des virgules)' -Multiple) }
    $selected
}

function Get-DeploymentSolutions($Lines) {
    foreach ($line in $Lines) {
        if ($line -match '^\s*([a-z0-9_]+)\s+(.+?)\s+(\d+(?:\.\d+){1,3})\s+(False|Vrai|True|Faux)\s*$') {
            $name,$title,$version,$managed = $Matches[1],$Matches[2],$Matches[3],$Matches[4]
            if ($name -in 'Default','Active','Ribbon' -or $title -eq 'Common Data Services Default Solution') { continue }
            [pscustomobject]@{Label="$name  $version  ($title)"; Name=$name; Version=$version; Managed=$managed -in 'True','Vrai'}
        }
    }
}

function Get-DeploymentArtifacts([long]$RunId=0) {
    $endpoint = if ($RunId) { "runs/$RunId/artifacts" } else { 'artifacts' }
    $pages = (Invoke-GitHub api "repos/$repo/actions/$($endpoint)?per_page=100" --paginate --slurp | Out-String | ConvertFrom-Json)
    $workflow = Invoke-GitHub api "repos/$repo/actions/workflows/export-vindilog.yml" --jq '.id'
    $runs = @{}
    foreach ($page in $pages) {
        foreach ($item in $page.artifacts) {
            if ($item.expired -or $item.workflow_run.head_branch -ne 'main' -or
                $item.name -cnotmatch '^([A-Za-z0-9_]+)-managed-(\d+\.\d+\.\d+\.\d+)-\d+-\d+(?:-from-([a-z0-9-]+\.crm\d*\.dynamics\.com))?$') { continue }
            $solutionName,$version = $Matches[1],$Matches[2]
            $sourceUrl = if ($Matches[3]) { "https://$($Matches[3])" } else { '' }
            $id = [string]$item.workflow_run.id
            if ($RunId -and $id -ne "$RunId") { continue }
            if (!$runs.ContainsKey($id)) {
                $runs[$id] = Invoke-GitHub api "repos/$repo/actions/runs/$id" | Out-String | ConvertFrom-Json
            }
            $run = $runs[$id]
            if ($run.workflow_id -ne $workflow -or $run.event -ne 'workflow_dispatch' -or
                $run.conclusion -ne 'success' -or $run.head_repository.full_name -ne $repo -or
                $run.head_branch -ne 'main' -or $run.head_sha -ne $item.workflow_run.head_sha) { continue }
            [pscustomobject]@{Label="$($item.name)  #$($item.id)  $($item.created_at)"; Name=$item.name
                CreatedAt=[datetimeoffset]$item.created_at; SourceUrl=$sourceUrl; Solution=$solutionName; Version=$version; Id=$item.id; Run=$id}
        }
    }
}

function Select-ExportArtifact($NewArtifact) {
    Write-Host "`nArtefact proposé par GitHub Actions"
    Write-Host $NewArtifact.Label
    while ($true) {
        $answer = ([string](Read-Host 'Utiliser cet artefact ? [Entrée/O] Oui, [N] choisir un ancien export, [0] annuler')).Trim()
        if ($answer -in '', 'O') { return $NewArtifact }
        if ($answer -eq '0') { return }
        if ($answer -ne 'N') { Write-Host 'Réponses possibles : Entrée, O, N ou 0.'; continue }

        Write-Host "Recherche des exports précédents de $($NewArtifact.Solution) sur main…"
        $older = @(Get-DeploymentArtifacts | Where-Object {
            $_.Solution -ceq $NewArtifact.Solution -and $_.Id -ne $NewArtifact.Id -and
            ($_.CreatedAt -lt $NewArtifact.CreatedAt -or
                ($_.CreatedAt -eq $NewArtifact.CreatedAt -and [long]$_.Id -lt [long]$NewArtifact.Id))
        } | Sort-Object CreatedAt, Id -Descending)
        if (!$older.Count) {
            Write-Host 'Aucun export précédent valide et non expiré pour cette solution.'
            continue
        }
        Write-Host 'La version doit être strictement supérieure à celle de la cible.'
        return Select-DeploymentItem $older 'Numéro du paquet à déployer'
    }
}

function Start-DeploymentRun($Workflow, $Fields) {
    $parameters = @('workflow','run',$Workflow,'--ref','main','-R',$repo)
    foreach ($key in $Fields.Keys) { $parameters += @('-f',"$key=$($Fields[$key])") }
    $url = Invoke-GitHub @parameters | Out-String
    Write-Host $url.Trim()
    if ($url -notmatch '/actions/runs/(\d+)') {
        throw "Identifiant non retourné. Consultez https://github.com/$repo/actions avant de relancer."
    }
    $id = $Matches[1]
    $deadline = [datetime]::UtcNow.AddMinutes(75)
    $previous = ''
    do {
        $run = Invoke-GitHub run view $id -R $repo --json 'status,conclusion,jobs' | Out-String | ConvertFrom-Json
        $step = @($run.jobs.steps | Where-Object status -eq in_progress).name -join ', '
        $state = "$($run.status) $step"
        if ($state -ne $previous) { Write-Host $state; $previous=$state }
        if ($run.status -eq 'completed') {
            if ($run.conclusion -ne 'success') {
                $failed = ($run.jobs.steps | Where-Object conclusion -eq failure).name -join ', '
                throw "Exécution $id : $($run.conclusion) $failed. $url"
            }
            return [long]$id
        }
        Start-Sleep -Seconds 10
    } while ([datetime]::UtcNow -lt $deadline)
    throw "Fin du suivi local. Vérifiez l'exécution $id sur GitHub."
}

function Get-DeploymentTemplate($Artifact) {
    $folder = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
    $null = New-Item -ItemType Directory -Path $folder
    try {
        $null = Invoke-GitHub run download $Artifact.Run -R $repo -n $Artifact.Name -D $folder
        $zip = Join-Path $folder "$($Artifact.Solution)_managed.zip"
        & "$PSScriptRoot/Test-SolutionArchive.ps1" -Path $zip -SolutionName $Artifact.Solution
        $file = Join-Path $folder 'settings.json'
        $null = Invoke-PowerPlatform solution create-settings --solution-zip $zip --settings-file $file
        $template = Get-Content -Encoding UTF8 -Raw -LiteralPath $file | ConvertFrom-Json
        Add-ConnectorMetadata $template $zip
        $template
    } finally {
        Remove-Item -LiteralPath $folder -Recurse -Force
    }
}

function Add-ConnectorMetadata($Template, $ZipPath) {
    if ($PSVersionTable.PSEdition -eq 'Desktop') { Add-Type -AssemblyName System.IO.Compression.FileSystem }
    $zip = [IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        $options = [Xml.XmlReaderSettings]::new()
        $options.DtdProcessing = 'Prohibit'
        $options.XmlResolver = $null
        $stream = $zip.GetEntry('customizations.xml').Open()
        try {
            $reader = [Xml.XmlReader]::Create($stream,$options)
            try {
                $xml = [Xml.XmlDocument]::new()
                $xml.XmlResolver = $null
                $xml.Load($reader)
            } finally { $reader.Dispose() }
        } finally { $stream.Dispose() }
        foreach ($node in $xml.SelectNodes("//*[local-name()='connectionreference'][customconnectorid]")) {
            $key = $node.GetAttribute('connectionreferencelogicalname')
            $refs = @($Template.ConnectionReferences | Where-Object LogicalName -eq $key)
            $id = [guid]$node.customconnectorid.connectorid
            if ($id -eq [guid]::Empty -or $refs.Count -ne 1 -or $refs[0].ConnectorId -ne $node.connectorid) {
                throw "Modèle PAC incompatible avec le connecteur personnalisé $key."
            }
            $refs[0] | Add-Member -NotePropertyName CustomConnectorGuid -NotePropertyValue "$id"
        }
    } finally { $zip.Dispose() }
}

function Resolve-TargetConnectors($Settings, $Url) {
    foreach ($ref in $Settings.ConnectionReferences) {
        if (!$ref.CustomConnectorGuid) { continue }
        $id = [guid]$ref.CustomConnectorGuid
        $query = "<fetch><entity name='connector'><attribute name='connectorinternalid'/><filter><condition attribute='connectorid' operator='eq' value='$id'/></filter></entity></fetch>"
        $rows = Invoke-PowerPlatform env fetch --environment $Url --xml $query
        $ids = @(foreach ($line in $rows) {
            if ($line -match "^\s*(shared_[a-z0-9_.-]+)\s+$id\s*$") { $Matches[1] }
        })
        if ($ids.Count -ne 1) { throw "Connecteur personnalisé $id absent ou ambigu dans $Url." }
        $ref.ConnectorId = "/providers/Microsoft.PowerApps/apis/$($ids[0])"
        $ref.PSObject.Properties.Remove('CustomConnectorGuid')
    }
}

function Get-ConnectorChoices($Lines, $Connector) {
    $api = ($Connector -split '/')[-1]
    if (!$api) { throw 'Connecteur sans identifiant.' }
    foreach ($line in $Lines) {
        if ($line -match '^\s*(\S+)\s+(.+?)\s+(\S+)\s+(Connected|Connecté|Connectée)\s*$') {
            $id,$name,$provider = $Matches[1],$Matches[2],$Matches[3]
            if (($provider -split '/')[-1] -ne $api) { continue }
            $id = ($id -split '/')[-1]
            if ($id -notmatch '^[a-z0-9_.-]+$') { continue }
            [pscustomobject]@{Label="$name ($id)"; Id=$id}
        }
    }
}

function Set-DeploymentParameters($Target, $Artifact, $Template, [switch]$Inspect, [switch]$Configure) {
    $settings = $Template | ConvertTo-Json -Depth 20 | ConvertFrom-Json
    Resolve-TargetConnectors $settings $Target.Url
    $refs = @($settings.ConnectionReferences | Where-Object LogicalName)
    $vars = @($settings.EnvironmentVariables | Where-Object SchemaName)
    Write-Host "$($Target.Label) : $($refs.Count) références, $($vars.Count) variables."
    if (!$refs.Count -and !$vars.Count) { return 'auto' }
    $secret = "DEPLOY_$($Target.Alias)_$($Artifact.Solution)".ToUpperInvariant()
    $names = @(Invoke-GitHub secret list -R $repo --env "vindilog-$($Target.Alias)" --json name --jq '.[].name')
    $exists = $secret -in $names
    Write-Host "Secret d’environnement $secret présent : $exists"
    if ($exists -and !$Inspect -and !$Configure -and (Read-Host 'Réutiliser ces paramètres sans les modifier ? (O/N)') -eq 'O') { return 'required' }
    $lines = if ($refs.Count) { Invoke-PowerPlatform connection list --environment $Target.Url }
    foreach ($ref in $refs) {
        $count = @(Get-ConnectorChoices $lines $ref.ConnectorId).Count
        Write-Host "$($ref.LogicalName) : $count connexion(s) compatible(s) visible(s)"
    }
    foreach ($v in $vars) { Write-Host "Variable : $($v.SchemaName)" }
    if ($Inspect) { return 'inspect' }
    if ($Configure) { $mode = 'C' } else { $mode = Read-Host 'Configurer les paramètres (C), laisser Dataverse gérer les valeurs sans fichier (D), annuler (0)' }
    if ($mode -eq 'D') { return 'native' }
    if ($mode -ne 'C') { throw 'Configuration annulée.' }
    foreach ($ref in $refs) {
        $choices = @(Get-ConnectorChoices $lines $ref.ConnectorId)
        while (!$choices.Count) {
            $link = "https://make.powerapps.com/environments/$($Target.Id)/connections"
            Write-Host "Autorisez $($ref.ConnectorId) pour $($ref.LogicalName) sur $link"
            $action = Read-Host 'Ouvrir la page (O), actualiser (A), annuler (0)'
            if ($action -eq 'O') {
                Start-Process $link
                $null = Read-Host 'Après autorisation, appuyez sur Entrée'
            } elseif ($action -ne "A") { throw "Connexion manquante." }
            $lines = Invoke-PowerPlatform connection list --environment $Target.Url
            $choices = @(Get-ConnectorChoices $lines $ref.ConnectorId)
        }
        $selected = if ($choices.Count -eq 1) { $choices[0] } else { Select-DeploymentItem $choices $ref.LogicalName }
        Write-Host "$($ref.LogicalName) → $($selected.Label)"
        $ref | Add-Member -NotePropertyName ConnectionId -NotePropertyValue $selected.Id -Force
    }
    foreach ($v in $vars) {
        $v | Add-Member -NotePropertyName Value -NotePropertyValue ([Net.NetworkCredential]::new("", (Read-Host "Valeur cible de $($v.SchemaName)" -AsSecureString)).Password) -Force
        if ([string]::IsNullOrEmpty($v.Value)) { throw 'Valeur vide, configuration annulée.' }
    }
    if ((Read-Host "Créer ou remplacer le secret $secret dans vindilog-$($Target.Alias) pour les prochains imports ? (O/N)") -ne 'O') {
        throw 'Enregistrement annulé.'
    }
    $OutputEncoding = [Text.UTF8Encoding]::new($false)
    $settings | ConvertTo-Json -Depth 20 -Compress | & $gh secret set $secret -R $repo --env "vindilog-$($Target.Alias)"
    if ($LASTEXITCODE) { throw 'Échec pendant la sauvegarde des paramètres.' }
    'required'
}


function Invoke-DeploymentTargets($selected, $artifact, $template, $task) {
    $failures = @()
    foreach ($destination in $selected) {
        try {
            $current = Get-DeploymentSolutions (Invoke-PowerPlatform solution list --environment $destination.Url) |
                Where-Object Name -eq $artifact.Solution
            if ($current) {
                Write-Host "$($destination.Alias) : $($current.Label) Managed=$($current.Managed)"
                if ($task -in 'Deploy','Both','Promote' -and $current.Managed -and [version]$current.Version -eq [version]$artifact.Version) {
                    Write-Host "Version déjà présente sur $($destination.Alias). Aucun import. La version seule ne prouve pas l’identité du contenu."
                    continue
                }
                if ($task -in 'Deploy','Both','Promote' -and [version]$current.Version -gt [version]$artifact.Version) {
                    throw 'Artefact identique ou plus ancien. Utilisez le choix 3 pour générer une version supérieure.'
                }
                if (!$current.Managed) {
                    throw 'Conflit avec la solution déjà installée.'
                }
            }
            $mode = Set-DeploymentParameters $destination $artifact $template -Inspect:($task -eq 'Inspect') -Configure:($task -eq 'Configure')
            if ($task -in 'Inspect','Configure') { continue }
            if ((Read-Host "Importer $($artifact.Label) vers $($destination.Label) avec le mode $mode ? (O/N)") -ne 'O') {
                Write-Host "Import ignoré sur $($destination.Alias)"
                continue
            }
            $id = Start-DeploymentRun deploy-test.yml @{solution=$artifact.Solution;target=$destination.Alias;artifact_id=$artifact.Id;settings_mode=$mode}
            Write-Host "Import vérifié sur $($destination.Alias) · exécution $id"
        } catch {
            $failures += $destination.Alias
            Write-Warning "$($destination.Alias) : $_"
        }
    }
    if ($failures.Count) { throw "Échec sur $($failures -join ', ')." }
}
function Get-ReusedArtifactId([long]$RunId) {
    $data = Invoke-GitHub api "repos/$repo/actions/runs/$RunId/artifacts" | Out-String | ConvertFrom-Json
    $selection = @($data.artifacts | Where-Object name -like "selection-$RunId-*")
    if (!$selection.Count) { return 0 }
    $folder = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
    $null = New-Item -ItemType Directory $folder
    try {
        $last = $selection | Sort-Object id -Descending | Select-Object -First 1
        $null = Invoke-GitHub run download $RunId -R $repo -n $last.name -D $folder
        $item = Get-Content "$folder/selection.json" -Raw | ConvertFrom-Json
        if ([long]$item.id -lt 1) { throw 'Identifiant de réutilisation invalide.' }
        [long]$item.id
    } finally { Remove-Item -LiteralPath $folder -Recurse -Force }
}
