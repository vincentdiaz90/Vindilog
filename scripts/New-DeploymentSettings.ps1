#requires -Version 5.1
function New-DeploymentSettings($Plan, [array]$Variables=@()) {
    if (!$Plan.Ready -or $Plan.Bindings.Count -ne $Plan.Total) { throw 'Connexions incomplètes.' }
    [pscustomobject]@{ConnectionReferences=@($Plan.Bindings); EnvironmentVariables=@($Variables)}
}

function Get-ConnectionRules([string]$Json) {
    $rules = @{}
    if ($Json) {
        try { $obj = $Json | ConvertFrom-Json -ErrorAction Stop } catch { throw 'Règles de connexion JSON invalides.' }
        if ($obj -isnot [pscustomobject]) { throw 'Objet de règles attendu.' }
        foreach ($p in $obj.PSObject.Properties) {
            if ($p.Name -notmatch '^[a-z0-9_.-]+$' -or $p.Value -isnot [string] -or $p.Value -notmatch '^[a-z0-9_.-]+$') { throw 'Règle de connexion invalide.' }
            $rules[$p.Name] = $p.Value
        }
    }
    $rules
}
