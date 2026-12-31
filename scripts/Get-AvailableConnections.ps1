#requires -Version 5.1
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


function Get-AvailableConnections($Target, $References) {
    $apis = @($References | Where-Object ConnectorId | ForEach-Object { ($_.ConnectorId -split '/')[-1] } | Sort-Object -Unique)
    $inventory = @{}
    if ($apis.Count) {
        $rows = @(Invoke-PowerPlatform connection list --environment $Target.Url)
        foreach ($apiName in $apis) {
            $inventory[$apiName] = @(Get-ConnectorChoices $rows $apiName | Sort-Object Id -Unique)
        }
    }
    $inventory
}
