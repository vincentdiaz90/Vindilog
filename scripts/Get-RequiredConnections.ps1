#requires -Version 5.1
function Get-RequiredConnections([string]$Path) {
    $zip = (Resolve-Path -LiteralPath $Path).Path
    $folder = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
    $null = New-Item -ItemType Directory $folder
    try {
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
