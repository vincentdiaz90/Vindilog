#requires -Version 7.0
<#
.SYNOPSIS
Resout les dependances non gerees d'une solution Dataverse avant son export.

.DESCRIPTION
Le script ne fixe AUCUN nombre maximal de passages. Il relit les dependances
apres chaque serie d'ajouts, jusqu'a ce que Dataverse n'en retourne plus.
Il bloque un cycle, une erreur API, une dependance externe ou un depassement
du budget de temps. Il ajoute des composants existants dans la solution DEV :
il ne recree ni ne supprime ces composants.

SelfTest permet de tester le moteur de resolution sans connexion a Dataverse.
#>

[CmdletBinding(DefaultParameterSetName = 'Resolve')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Resolve')]
    [string]$EnvironmentUrl,

    [Parameter(Mandatory, ParameterSetName = 'Resolve')]
    [ValidatePattern('^[A-Za-z0-9_]+$')]
    [string]$SolutionName,

    [Parameter(ParameterSetName = 'Resolve')]
    [ValidateRange(1, 240)]
    [int]$TimeoutMinutes = 30,

    [Parameter(Mandatory, ParameterSetName = 'Test')]
    [switch]$SelfTest
)

# Toute erreur PowerShell doit interrompre le script et donc le workflow.
$ErrorActionPreference = 'Stop'

# Le chronometre impose une duree de securite, PAS une profondeur maximale.
$clock = [System.Diagnostics.Stopwatch]::StartNew()
$budget = [TimeSpan]::FromMinutes($TimeoutMinutes)

function Assert-TimeBudget {
    # Verifie le budget avant chaque passage ou appel HTTP.
    if ($clock.Elapsed -ge $budget) {
        throw "Budget de temps depasse ($TimeoutMinutes minutes). Export bloque."
    }
}

function Get-ComponentKey {
    param([string]$Id, [int]$Type)

    # Un GUID seul ne suffit pas : on identifie un composant par son type ET son ID.
    $guid = [guid]::Empty
    if ($Type -le 0 -or -not [guid]::TryParse($Id, [ref]$guid) -or $guid -eq [guid]::Empty) {
        throw "Identifiant ou type de composant invalide : $Type / $Id"
    }

    # Normalise le GUID pour que deux representations identiques soient dedupliquees.
    return ('{0}:{1}' -f $Type, $guid.ToString('D'))
}

function Get-UniqueDependencies {
    param([object[]]$Dependencies)

    # Dictionnaire en memoire uniquement. Plusieurs flux peuvent partager une reference.
    $unique = @{}
    foreach ($dependency in $Dependencies) {
        $key = Get-ComponentKey -Id $dependency.requiredcomponentobjectid -Type $dependency.requiredcomponenttype

        if (-not $unique.ContainsKey($key)) {
            $unique[$key] = $dependency
        }
        elseif ($unique[$key].requiredcomponentbasesolutionid -ne $dependency.requiredcomponentbasesolutionid) {
            # Une origine incoherente est un motif d'arret, pas un choix arbitraire.
            throw "Origines contradictoires pour $key."
        }
    }

    # Tri stable : le resultat ne depend pas de l'ordre renvoye par l'API.
    foreach ($key in ($unique.Keys | Sort-Object)) {
        $unique[$key]
    }
}

function Resolve-DependencyClosure {
    param(
        [Parameter(Mandatory)][scriptblock]$ReadMissing,
        [Parameter(Mandatory)][scriptblock]$PrepareAdds,
        [Parameter(Mandatory)][scriptblock]$AddComponent
    )

    # Les blocs de code passes en parametres separent l'algorithme de Dataverse.
    # Le meme moteur peut donc fonctionner avec l'API reelle ou des donnees de test.
    $visitedStates = [System.Collections.Generic.HashSet[string]]::new()
    $pass = 0
    $addedCount = 0

    while ($true) {
        Assert-TimeBudget

        # @() garantit une collection meme si l'API retourne zero ou un element.
        $raw = @(& $ReadMissing)
        $missing = @(Get-UniqueDependencies -Dependencies $raw)
        Assert-TimeBudget

        if ($missing.Count -eq 0) {
            # UNIQUE condition de reussite : une nouvelle lecture ne trouve rien.
            Write-Host "Resolution terminee : $pass passage(s), $addedCount demande(s) d'ajout."
            return
        }

        # L'identite du groupe complet, plutot que son nombre, permet de detecter
        # les cycles meme lorsque le nombre de dependances augmente temporairement.
        $signature = ($missing | ForEach-Object {
            Get-ComponentKey -Id $_.requiredcomponentobjectid -Type $_.requiredcomponenttype
        }) -join '|'

        if (-not $visitedStates.Add($signature)) {
            throw "Cycle ou absence de progression : composants encore manquants : $signature"
        }

        $pass++
        Write-Host "Passage $pass : $($missing.Count) composant(s) manquant(s) distinct(s)."

        # Prepare et valide TOUT le lot avant le premier ajout de ce passage.
        $plan = @(& $PrepareAdds -Dependencies $missing)

        if ($plan.Count -eq 0) {
            throw "Aucun composant ne peut etre ajoute alors qu'il reste des dependances."
        }

        # Un second dedoublonnage est necessaire apres conversion plugin -> assembly.
        $planned = @{}
        foreach ($component in $plan) {
            $key = Get-ComponentKey -Id $component.Id -Type $component.Type
            $planned[$key] = $component
        }

        foreach ($key in ($planned.Keys | Sort-Object)) {
            Assert-TimeBudget
            Write-Host "Ajout : $key"
            & $AddComponent -Component $planned[$key] | Out-Null
            $addedCount++
        }

        # Retour au debut : une NOUVELLE lecture permet de decouvrir les
        # dependances introduites par les composants que nous venons d'ajouter.
    }
}

# ------------------------------------------------------------
# Tests sans connexion : le moteur recoit des fonctions simulees.
# ------------------------------------------------------------
function Invoke-SelfTests {
    $base = [guid]::NewGuid().ToString()
    $items = @(1..75 | ForEach-Object {
        [pscustomobject]@{
            requiredcomponentobjectid = [guid]::NewGuid().ToString()
            requiredcomponenttype = 61
            requiredcomponentbasesolutionid = $base
        }
    })

    # Le plan simule un ajout direct, sans classe de plugin ou service distant.
    $plan = {
        param($Dependencies)
        foreach ($dependency in $Dependencies) {
            [pscustomobject]@{
                Id = $dependency.requiredcomponentobjectid
                Type = $dependency.requiredcomponenttype
            }
        }
    }

    # Test : 75 niveaux successifs, chacun retourne deux fois le meme composant.
    # Le dictionnaire doit eliminer les doublons et la boucle doit depasser 50.
    $state = @{ Index = 0; Added = 0 }
    $read = {
        if ($state.Index -lt $items.Count) {
            $items[$state.Index]
            $items[$state.Index]
        }
    }.GetNewClosure()

    $add = {
        param($Component)
        if ($Component.Id -ne $items[$state.Index].requiredcomponentobjectid) {
            throw "Composant inattendu dans le test."
        }
        $state.Index++
        $state.Added++
    }.GetNewClosure()

    Resolve-DependencyClosure -ReadMissing $read -PrepareAdds $plan -AddComponent $add

    if ($state.Added -ne 75) {
        throw "SelfTest : le moteur doit effectuer exactement 75 ajouts."
    }
    Write-Host "PASS : profondeur 75, doublons elimines."

    # Test : aucun composant a traiter = aucun ajout.
    Resolve-DependencyClosure -ReadMissing {} -PrepareAdds { throw 'Plan non attendu' } -AddComponent { throw 'Ajout non attendu' }
    Write-Host "PASS : solution deja complete."

    # Test : un ajout pretendument reussi mais sans effet doit bloquer la boucle.
    $stuck = { $items[0] }.GetNewClosure()
    $caught = $false
    try {
        Resolve-DependencyClosure -ReadMissing $stuck -PrepareAdds $plan -AddComponent {}
    }
    catch {
        if ($_.Exception.Message -notlike 'Cycle ou absence de progression*') { throw }
        $caught = $true
    }
    if (-not $caught) { throw 'SelfTest : absence de progression non detectee.' }
    Write-Host "PASS : absence de progression detectee."

    # Test : etat A -> B -> A. Compare avec TOUS les etats, pas seulement le dernier.
    $cycleState = @{ Index = 0 }
    $cycleRead = { $items[$cycleState.Index] }.GetNewClosure()
    $cycleAdd = {
        param($Component)
        $cycleState.Index = 1 - $cycleState.Index
    }.GetNewClosure()
    $caught = $false
    try {
        Resolve-DependencyClosure -ReadMissing $cycleRead -PrepareAdds $plan -AddComponent $cycleAdd
    }
    catch {
        if ($_.Exception.Message -notlike 'Cycle ou absence de progression*') { throw }
        $caught = $true
    }
    if (-not $caught) { throw 'SelfTest : cycle non detecte.' }
    Write-Host "PASS : cycle A-B-A detecte."

    # Test : le plan rejette une dependance avant toute ecriture.
    $caught = $false
    try {
        Resolve-DependencyClosure -ReadMissing $stuck -PrepareAdds { throw 'Dependance externe simulee' } -AddComponent { throw 'Ajout non attendu' }
    }
    catch {
        if ($_.Exception.Message -ne 'Dependance externe simulee') { throw }
        $caught = $true
    }
    if (-not $caught) { throw 'SelfTest : blocage du plan non detecte.' }
    Write-Host "PASS : rejet du plan avant ecriture."
    Write-Host 'Tous les tests du moteur ont reussi.'
}

if ($SelfTest) {
    Invoke-SelfTests
    return  # Ne jamais authentifier ni modifier Dataverse dans ce mode.
}

# ------------------------------------------------------------
# 1. Configuration et authentification
# ------------------------------------------------------------
$EnvironmentUrl = $EnvironmentUrl.TrimEnd('/')
$orgUri = [Uri]$EnvironmentUrl

# Evite un endpoint ambigu, un protocole non chiffre ou une URL avec credentials.
if (-not $orgUri.IsAbsoluteUri -or $orgUri.Scheme -ne 'https' -or
    $orgUri.AbsolutePath -ne '/' -or $orgUri.UserInfo -or $orgUri.Query -or $orgUri.Fragment) {
    throw 'Fournir une URL HTTPS absolue de l environnement, sans chemin ni parametre.'
}
$api = "$EnvironmentUrl/api/data/v9.2"

# azure/login a deja authentifie l'application Entra ID avec OIDC.
# On demande uniquement un jeton pour la ressource Dataverse DEV.
$token = az account get-access-token --resource $EnvironmentUrl --query accessToken --output tsv --only-show-errors
if ($LASTEXITCODE -ne 0 -or -not $token) {
    throw 'Impossible de recuperer le jeton Dataverse.'
}
$token = ([string]$token).Trim()
if ($env:GITHUB_ACTIONS -eq 'true') {
    # Enregistre le jeton comme secret masque dans les logs GitHub.
    Write-Host "::add-mask::$token"
}
$headers = @{
    Authorization = "Bearer $token"
    Accept = 'application/json'
    'OData-Version' = '4.0'
    'OData-MaxVersion' = '4.0'
}

# ------------------------------------------------------------
# 2. Fonction commune a tous les appels HTTP
# ------------------------------------------------------------
function Invoke-DataverseRequest {
    param([string]$Uri, [ValidateSet('Get','Post')][string]$Method = 'Get', [hashtable]$Body)

    # N'envoie jamais le Bearer token a une autre origine (y compris via nextLink).
    $requestUri = [Uri]$Uri
    if (-not $requestUri.IsAbsoluteUri -or $requestUri.Scheme -ne $orgUri.Scheme -or
        $requestUri.Host -ne $orgUri.Host -or $requestUri.Port -ne $orgUri.Port -or
        $requestUri.UserInfo -or -not $requestUri.AbsolutePath.StartsWith('/api/data/v9.2/', [StringComparison]::OrdinalIgnoreCase)) {
        throw 'URL Dataverse non autorisee.'
    }

    while ($true) {
        Assert-TimeBudget
        # Limite egalement la duree d'une requete individuelle au temps restant.
        $remaining = ($budget - $clock.Elapsed).TotalSeconds
        $requestTimeout = [int][Math]::Max(1, [Math]::Min(120, [Math]::Ceiling($remaining)))

        $arguments = @{
            Uri = $Uri
            Method = $Method
            Headers = $headers
            TimeoutSec = $requestTimeout
            MaximumRedirection = 0
            ErrorAction = 'Stop'
        }
        # Depuis PowerShell 7.4, le delai de lecture est distinct du delai de connexion.
        if ($PSVersionTable.PSVersion -ge [version]'7.4') {
            $arguments.OperationTimeoutSeconds = $requestTimeout
        }
        if ($Method -eq 'Post') {
            $arguments.ContentType = 'application/json; charset=utf-8'
            $arguments.Body = ($Body | ConvertTo-Json -Depth 10)
        }

        try {
            return (Invoke-RestMethod @arguments)
        }
        catch {
            $response = $_.Exception.Response
            # 429 = Dataverse rejette temporairement une requete (limite de service).
            # Respecte Retry-After. NE rejoue PAS automatiquement un POST sur timeout
            # ou erreur 5xx : son effet peut etre incertain. Un nouveau run relevera l'etat.
            if ($null -eq $response -or [int]$response.StatusCode -ne 429) {
                throw
            }

            $delay = 10
            $retry = $response.Headers.RetryAfter
            if ($null -ne $retry) {
                if ($null -ne $retry.Delta) {
                    $delay = [Math]::Max(1, [Math]::Ceiling($retry.Delta.TotalSeconds))
                }
                elseif ($null -ne $retry.Date) {
                    $delay = [Math]::Max(1, [Math]::Ceiling(($retry.Date - [DateTimeOffset]::UtcNow).TotalSeconds))
                }
            }
            if ($delay -ge ($budget - $clock.Elapsed).TotalSeconds) {
                throw 'Dataverse demande une attente incompatible avec le budget restant.'
            }
            Write-Host "Limitation Dataverse (429). Attente de $delay seconde(s)."
            Start-Sleep -Seconds $delay
        }
    }
}

# Verifie que la solution existe et est bien non geree AVANT tout ajout.
$filter = [Uri]::EscapeDataString("uniquename eq '$SolutionName'")
$source = Invoke-DataverseRequest -Uri "$api/solutions?`$select=solutionid,uniquename,ismanaged&`$filter=$filter"
if ($null -eq $source.value -or @($source.value).Count -ne 1 -or $source.value[0].ismanaged -ne $false) {
    throw "Solution non geree '$SolutionName' introuvable dans DEV."
}
Write-Host "Solution validee : $SolutionName ($EnvironmentUrl)"

# ------------------------------------------------------------
# 3. Lire toutes les dependances, y compris les pages suivantes
# ------------------------------------------------------------
function Get-MissingComponents {
    $next = "$api/RetrieveMissingDependencies(SolutionUniqueName='$SolutionName')"
    $visitedPages = [System.Collections.Generic.HashSet[string]]::new()

    while ($next) {
        # Une pagination circulaire doit egalement etre bloquee.
        if (-not $visitedPages.Add($next)) {
            throw 'Cycle de pagination detecte.'
        }

        $page = Invoke-DataverseRequest -Uri $next

        # Une reponse absente ou invalide ne signifie PAS "zero dependance".
        if ($null -eq $page -or $null -eq $page.PSObject.Properties['value'] -or $null -eq $page.value) {
            throw 'Reponse de dependances invalide.'
        }

        foreach ($dependency in $page.value) {
            $dependency
        }
        $next = $page.'@odata.nextLink'
    }
}

# ------------------------------------------------------------
# 4. Preparer la liste d'ajouts et en controler la provenance
# ------------------------------------------------------------
$baseSolutions = @{} # Cache en memoire uniquement, jamais ecrit sur disque.

function New-AdditionPlan {
    param([object[]]$Dependencies)

    foreach ($dependency in $Dependencies) {
        $baseId = [guid]::Empty
        if (-not [guid]::TryParse([string]$dependency.requiredcomponentbasesolutionid, [ref]$baseId) -or $baseId -eq [guid]::Empty) {
            throw 'Solution d origine introuvable pour une dependance.'
        }
        $baseKey = $baseId.ToString('D')

        # Plusieurs dependances appartiennent souvent a la meme solution d'origine.
        # On ne pose donc la question a Dataverse qu'une fois par identifiant.
        if (-not $baseSolutions.ContainsKey($baseKey)) {
            $baseSolutions[$baseKey] = Invoke-DataverseRequest -Uri "$api/solutions($baseKey)?`$select=uniquename,ismanaged"
        }
        $baseSolution = $baseSolutions[$baseKey]

        # Politique stricte : seuls les composants de la couche Active non geree
        # sont ajoutes. Les pre-requis geres tiers doivent etre traites explicitement.
        if ($baseSolution.ismanaged -ne $false -or $baseSolution.uniquename -ne 'Active') {
            throw "Dependance externe non importee automatiquement : $($baseSolution.uniquename) ; composant $($dependency.requiredcomponentobjectid)"
        }

        $id = [string]$dependency.requiredcomponentobjectid
        $type = [int]$dependency.requiredcomponenttype

        # Le type 90 identifie une classe de plugin. Le type 91 est son assembly.
        # On transporte l'assembly contenant le code compile et ses classes.
        if ($type -eq 90) {
            $plugin = Invoke-DataverseRequest -Uri "$api/plugintypes($id)?`$select=_pluginassemblyid_value"
            $id = [string]$plugin._pluginassemblyid_value
            $type = 91
            if (-not $id) { throw 'Assembly parent du plugin introuvable.' }
        }

        if ($type -eq 91) {
            $assembly = Invoke-DataverseRequest -Uri "$api/pluginassemblies($id)?`$select=name,ismanaged,_packageid_value"
            if ($assembly.ismanaged -ne $false) {
                throw "Assembly gere : $($assembly.name). Ajout automatique refuse."
            }
            if ($assembly._packageid_value) {
                throw "Assembly appartenant a un Plugin Package : $($assembly.name). Ce cas doit etre gere par le package, pas par un ajout isole."
            }
        }

        # Les types modernes (ex. Connection Reference) sont lus directement dans
        # la reponse Dataverse. Ne pas figer 10164 : cet identifiant peut varier.
        [pscustomobject]@{ Id = $id; Type = $type }
    }
}

# ------------------------------------------------------------
# 5. Ajout d'un composant EXISTANT a la solution
# ------------------------------------------------------------
function Add-ExistingComponent {
    param($Component)

    $body = @{
        ComponentId = $Component.Id
        ComponentType = $Component.Type
        SolutionUniqueName = $SolutionName
        # La boucle resout les dependances successives en verifiant leur provenance.
        # true deleguerait des ajouts implicites a Dataverse, sans ce controle.
        AddRequiredComponents = $false
        # Inclure les sous-composants des objets ajoutes (utile pour les tables
        # et assemblies, mais peut elargir le perimetre de la solution).
        DoNotIncludeSubcomponents = $false
    }

    try {
        Invoke-DataverseRequest -Uri "$api/AddSolutionComponent" -Method Post -Body $body | Out-Null
    }
    catch {
        throw "Echec de l'ajout type $($Component.Type), ID $($Component.Id) : $($_.Exception.Message)"
    }
}

# ------------------------------------------------------------
# 6. Lancer le meme moteur que celui utilise par les tests
# ------------------------------------------------------------
Resolve-DependencyClosure `
    -ReadMissing { Get-MissingComponents } `
    -PrepareAdds { param($Dependencies) New-AdditionPlan -Dependencies $Dependencies } `
    -AddComponent { param($Component) Add-ExistingComponent -Component $Component }
