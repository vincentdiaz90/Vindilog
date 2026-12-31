#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidatePattern('\Ahttps://[a-z0-9-]+\.crm\d*\.dynamics\.com\z')][string]$Url,
    [string]$SettingsFile,
    [switch]$AfterImport,
    [switch]$KeepTargetVariables
)
$ErrorActionPreference = 'Stop'
function Read-PackageXml($Entry) {
    $inputStream = $Entry.Open()
    try {
        $options = [Xml.XmlReaderSettings]::new()
        $options.DtdProcessing = 'Prohibit'
        $options.XmlResolver = $null
        $reader = [Xml.XmlReader]::Create($inputStream,$options)
        try {
            $doc = [Xml.XmlDocument]::new()
            $doc.XmlResolver = $null
            $doc.Load($reader)
            return $doc
        } finally { $reader.Dispose() }
    } finally { $inputStream.Dispose() }
}
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).Path)
try {
    $custom = Read-PackageXml $zip.GetEntry('customizations.xml')
    $flows = @($custom.SelectNodes("//*[local-name()='Workflow' and Category='5']"))
    $refs = @($custom.SelectNodes("//*[local-name()='connectionreference' and @connectionreferencelogicalname]"))
    $defs = @(foreach ($entry in $zip.Entries) {
        if ($entry.FullName -match '^environmentvariabledefinitions/[^/]+/environmentvariabledefinition.xml$') {
            (Read-PackageXml $entry).DocumentElement
        }
    })
} finally { $zip.Dispose() }
if ($SettingsFile -and (Test-Path -LiteralPath $SettingsFile)) {
    $settings = Get-Content -LiteralPath $SettingsFile -Raw | ConvertFrom-Json
    $expectedCount = if ($KeepTargetVariables) { 0 } else { $defs.Count }
    if ($settings.EnvironmentVariables -isnot [array] -or $settings.ConnectionReferences -isnot [array] -or
        $settings.EnvironmentVariables.Count -ne $expectedCount -or $settings.ConnectionReferences.Count -ne $refs.Count) {
        throw 'Le fichier de paramètres ne correspond pas au paquet.'
    }
} else { $settings = $null }
if ($refs.Count -or $defs.Count -or ($AfterImport -and $flows.Count)) {
    $token = az account get-access-token --resource $Url --query accessToken -o tsv --only-show-errors
    if ($LASTEXITCODE -or !$token) { throw 'Connexion Dataverse impossible.' }
    if ($env:GITHUB_ACTIONS) { Write-Host "::add-mask::$token" }
}
function Read-Target([string]$Query) {
    try {
        Invoke-RestMethod -Uri "$Url/api/data/v9.2/$Query" -Headers @{Authorization="Bearer $token"} -MaximumRedirection 0 -TimeoutSec 45
    } catch { throw 'Lecture des paramètres Dataverse impossible.' }
}
$checkValues = $settings -and !$KeepTargetVariables
foreach ($def in $defs) {
    $name = $def.GetAttribute('schemaname')
    if ($name -notmatch '\A[a-z0-9_]+\z') { throw 'Nom de variable inattendu.' }
    $configured = @($settings.EnvironmentVariables | Where-Object SchemaName -eq $name)
    if ($checkValues -and ($configured.Count -ne 1 -or [string]::IsNullOrWhiteSpace($configured[0].Value))) { throw "Paramètre absent ou vide : $name" }
    if (!$AfterImport -and ($checkValues -or $def.isrequired -ne '1' -or $def.defaultvalue)) { continue }
    $result = Read-Target "RetrieveEnvironmentVariableValue(DefinitionSchemaName='$name')"
    if ($checkValues -and [string]$result.Value -cne [string]$configured[0].Value) { throw "Valeur effective différente : $name" }
    if ([string]::IsNullOrWhiteSpace($result.Value)) {
        if ($def.isrequired -eq '1') { throw "Variable obligatoire vide : $name" }
        Write-Warning "Variable facultative vide : $name"
    } else { Write-Host "Variable renseignée : $name" }
}
foreach ($ref in $refs) {
    $name = $ref.GetAttribute('connectionreferencelogicalname')
    if ($name -notmatch '\A[a-z0-9_]+\z') { throw 'Nom de référence inattendu.' }
    $expectedConnector = [string]$ref.connectorid
    if ($ref.customconnectorid) {
        $connectorGuid = [guid]$ref.customconnectorid.connectorid
        if ($connectorGuid -eq [guid]::Empty) { throw "Connecteur personnalisé invalide : $name" }
        $targetConnector = Read-Target "connectors($connectorGuid)?`$select=connectorinternalid"
        if ($targetConnector.connectorinternalid -notmatch '\Ashared_[a-z0-9_.-]+\z') {
            throw "Identifiant de connecteur cible absent ou invalide : $name"
        }
        $expectedConnector = "/providers/Microsoft.PowerApps/apis/$($targetConnector.connectorinternalid)"
    }
    $configured = @($settings.ConnectionReferences | Where-Object LogicalName -eq $name)
    if ($settings -and ($configured.Count -ne 1 -or !$configured[0].ConnectionId -or $configured[0].ConnectorId -ne $expectedConnector)) {
        throw "Référence incompatible : $name"
    }
    if ($settings -and !$AfterImport) { continue }
    $filter = [uri]::EscapeDataString("connectionreferencelogicalname eq '$name'")
    $r = Read-Target "connectionreferences?`$select=connectionid,connectorid,statecode&`$filter=$filter"
    if ($r.value.Count -ne 1 -or !$r.value[0].connectionid -or $r.value[0].statecode -ne 0 -or
        $r.value[0].connectorid -ne $expectedConnector -or
        ($settings -and $r.value[0].connectionid -ne $configured[0].ConnectionId)) {
        throw "Association de connexion manquante ou incompatible : $name. Utilisez le choix 6."
    }
}
Write-Host "$($defs.Count) variables et $($refs.Count) références contrôlées."
if ($AfterImport) {
    foreach ($flow in $flows) {
        $id = [guid]$flow.GetAttribute('WorkflowId')
        $state = [string]$flow.StateCode
        if ($id -eq [guid]::Empty -or $state -notin '0','1') { throw 'Flux sans identité ou état valide.' }
        $actual = Read-Target "workflows($id)?`$select=category,statecode,resourceid"
        if ($actual.category -ne 5 -or [string]$actual.statecode -cne $state) {
            throw "État de flux inattendu pour $id. Vérifier les autorisations et connexions avant activation."
        }
        if ($state -eq '1' -and !$actual.resourceid) { throw "Flux actif sans ressource Power Automate : $id." }
    }
    Write-Host "$($flows.Count) états de flux contrôlés."
}
