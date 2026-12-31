# Vindilog · Déployer une solution Power Platform

Depuis la racine du clone GitHub, ouvrir Windows PowerShell 5.1 ou PowerShell 7 et lancer `./scripts/Start-Deployment.ps1`. Utiliser Git, GitHub CLI récent (testé avec 2.108.0) et Power Platform CLI (testé avec 1.47.1 en français). Le menu utilise le dépôt origin et les workflows publiés sur main. Les modifications locales ne sont pas exportées depuis Git. La solution est lue dans Dataverse.

## Premier lancement

Le menu propose une connexion GitHub si nécessaire. Si la découverte PAC échoue, il propose une authentification Microsoft. Le profil PAC local sert à l'inventaire. Sur GitHub, les jobs utilisent leur propre identité fédérée Entra et l’environnement GitHub `vindilog-<alias>` (`vindilog-dev` pour les exports et `vindilog-test` pour les imports TEST). Une autorisation accordée au développeur ne confère aucun droit supplémentaire au job.

| Choix | Comportement |
|---|---|
| 1 | Choisir une source et une solution non gérée. Choisir les cibles de référence pour le calcul de version. Après confirmation, compléter les dépendances, comparer le contenu, créer ou réutiliser le paquet et le sauvegarder sur ce PC. |
| 2 | Choisir un export réussi et non expiré sur main. Sélectionner une ou plusieurs cibles par numéro, séparées par des virgules. |
| 3 | Choisir les cibles avant l’export. Exporter puis appuyer sur Entrée ou O pour conserver l’artefact proposé. N liste les exports précédents réussis et non expirés de la même solution, du plus récent au plus ancien. Sélectionner un numéro pour garder les mêmes destinations. 0 annule le déploiement et conserve le nouvel export sur GitHub. |
| 4 | Afficher les quinze dernières exécutions sur main et leurs liens. |
| 5 | Diagnostiquer en lecture seule les solutions, la version cible, les références visibles et les variables requises. |
| 6 | Préparer les paramètres pour un artefact et ses destinations sans importer. |
| 7 | Promouvoir le même artefact vers une cible disposant d’un prédécesseur et d’une autorisation. |
| 8 | Sauvegarder un artefact GitHub encore disponible, sans connexion PAC. |
| 9 | Extraire et reconstruire localement les sources non gérées pour une revue Git. |
| 10 | Contrôler les connexions et les paramètres sur GitHub sans importer ni créer de connexion. |
| 0 | Quitter. |

Chaque import demande confirmation. Les cibles sont traitées successivement et une erreur est signalée sans annuler les autres. Interrompre le terminal ne stoppe pas un job lancé. Vérifier l’historique avant de relancer. Les anciennes commandes `./scripts/Deploy-Test.ps1` et `./scripts/Deploy-Test.ps1 -Export` restent disponibles pour VincentAiTest.

## Connexions et variables

Le menu génère un modèle temporaire avec PAC et supprime les fichiers téléchargés à la fin de la lecture. Il recherche les connexions du connecteur correspondant en état Connected. Il propose un choix en cas d’ambiguïté et peut ouvrir Power Apps si une autorisation manque. Les consentements OAuth et le partage avec l’identité d’import restent à effectuer si nécessaires. Un connecteur personnalisé doit exister dans la cible. Son GUID Dataverse, lu dans le ZIP, sert à retrouver son identifiant interne dans chaque destination. Le menu utilise cet identifiant pour sélectionner la connexion et GitHub le vérifie indépendamment avant et après import. Un connecteur absent ou ambigu bloque la configuration. Si les paramètres contiennent encore le nom interne de DEV, les régénérer avec le choix 6.

Saisir les valeurs de destination demandées (saisie masquée). Après confirmation, le menu remplace le JSON complet dans le secret GitHub d’environnement `DEPLOY_<CIBLE>_<SOLUTION>`, par exemple `DEPLOY_TEST_VINCENTAITEST`. Il faut pouvoir lister et, pour la configuration, modifier les secrets de vindilog-test. Un secret existant est réutilisable sans lecture de son contenu. Relancer le choix 6 en cas de changement de schéma ou de connexion.

Le mode required exige ce secret. Le mode native, sur choix explicite, laisse Dataverse gérer les paramètres sans fichier. Le mode auto prend en priorité le secret complet de la solution. Sans ce secret, il découvre les connexions visibles depuis GitHub et conserve les variables cibles ou leurs valeurs par défaut. Un import réussi ne garantit pas que les flux et connecteurs sont opérationnels.

## Version automatique

Les choix 1 et 3 et le workflow contrôlent les destinations avant la publication.

- Si la source est en retard sur une cible ou sur le dernier paquet disponible de cette source, réconcilier les modifications. Augmenter le numéro seul risquerait de réintroduire une ancienne fonctionnalité.
- À version égale au dernier paquet, un contenu identique réutilise son identifiant. La comparaison ignore l’ordre et les dates des entrées ZIP. Une différence dans un fichier compte comme un changement.
- Pour un nouveau contenu à la version de la cible la plus élevée, augmenter sa révision de 1 dans DEV et réexporter. Une version source déjà supérieure est conservée. Si cette version a déjà été publiée avec un autre contenu, le job bloque la collision et demande une révision manuelle.
- GitHub relit les versions et contrôle la concurrence avant l’écriture. Les dépendances ajoutées et la version appliquée dans DEV persistent même en cas d’échec ultérieur. Ne jamais retoucher le ZIP. Les artefacts existants restent inchangés.
- `preview` calcule la version théorique. `compare_only` exporte pour comparaison sans compléter les dépendances, modifier la version ou publier. Ces modes ne créent aucune preuve de déploiement.

## Contrôles et administration

- Le menu découvre les sources à chaque lancement avec `pac env list`. Sélectionner une organisation pour afficher ses solutions personnalisées non gérées. En ligne de commande, `-Source` accepte le nom complet, l’URL ou l’identifiant PAC. Dans GitHub Actions, saisir l’URL HTTPS de l’organisation Dataverse. L’identité fédérée doit pouvoir y lire la solution et compléter ses dépendances.
- Seules les destinations restent limitées par `scripts/environments.json`. Le menu et le workflow excluent la source inscrite dans le nom des nouveaux artefacts. Pour les anciens, vérifier manuellement la provenance. Limiter les droits de l’application aux organisations prévues. Pour une autre organisation, adapter la fédération, les identifiants Entra et les droits Dataverse des workflows.
- Les prérequis externes versionnés doivent être installés en Managed à une version au moins égale. Les contrôles natifs de Dataverse restent actifs. Le pipeline refuse une cible non gérée ou plus récente et confirme après import le nom unique, le statut Managed et la version exacte. Un import exige une version strictement supérieure à celle déjà installée.
- Pour contrôler une version déjà installée sans importer, sélectionner `verify_only` dans le workflow Deploy. Les étapes de préparation du secret et d’import seront ignorées.
- Tests hors ligne exécutés aussi par la CI sur push et pull request avec `./scripts/Resolve-SolutionDependencies.ps1 -SelfTest`, `./tests/Test-Cicd.ps1` et `./tests/Test-Deployment.ps1`.

## Sécurité des workflows · étape 01

Le menu découvre toujours les organisations accessibles au profil PAC. Pour le workflow Export, y compris en mode simulation, la variable de dépôt GitHub `VINDILOG_EXPORT_SOURCES` contient les URL HTTPS Dataverse autorisées, séparées par des virgules ou des retours à la ligne. Le job refuse une liste vide, une URL invalide, une source inconnue ou une organisation également déclarée comme destination dans `scripts/environments.json`. La vérification précède la connexion Azure. Les droits Dataverse du compte applicatif restent déterminants.

Les jobs avec OIDC se lancent manuellement sur main. Le diagnostic OIDC se limite à vérifier les connexions DEV et TEST. Il ne produit plus de ZIP. La CI des branches et des demandes de fusion vérifie les scripts sans jeton OIDC. Les actions sont fixées à des commits complets. Examiner les propositions hebdomadaires de Dependabot et vérifier les tests avant fusion.

Exécuter `./tests/Test-WorkflowSecurity.ps1` sous PowerShell 7. Ce test vérifie les règles de sélection des sources et la forme des workflows actuels. Il ne remplace pas les protections GitHub. Pour valider en ligne sans modifier Dataverse, utiliser le diagnostic OIDC, Export avec `preview`, puis Deploy avec `verify_only` sur une version déjà installée.

Le dépôt est public. La branche main impose une Pull Request à jour et les contrôles tests, plugins et code-app, administrateurs inclus. Aucun autre approbateur n’est exigé pour ce dépôt individuel. Les déploiements GitHub vindilog-test et vindilog-dev sont réservés aux branches protégées.

Les artefacts GitHub d’un dépôt public sont téléchargeables par d’autres utilisateurs. Avant une publication, vérifier le contenu du ZIP, les journaux et les métadonnées. La variable de dépôt `VINDILOG_PUBLIC_SOLUTIONS` liste les noms uniques autorisés séparés par des virgules. Seule la solution pilote est autorisée initialement. Les modes preview et compare_only ne publient aucun ZIP. Cette restriction ne retire aucun fichier historique.

La CI compile les tests sans signature. Pour une livraison signée, fournir la clé privée hors Git au projet local. Considérer la clé historique comme exposée et préparer la migration de l’assembly et de ses étapes avant toute réutilisation en production.

### Séparer la fédération DEV

Le workflow d’export et le diagnostic de la source utilisent exclusivement l’environnement GitHub protégé `vindilog-dev`. Ses variables `DATAVERSE_APP_ID` et `DATAVERSE_TENANT_ID` pointent vers l’application monolocataire `Vindilog-ALM-Export`. Reprendre le sujet OIDC exact du dépôt avec le suffixe `environment:vindilog-dev`. Conserver les identifiants numériques du propriétaire et du dépôt quand ils figurent dans le sujet. Utiliser l’émetteur GitHub et l’audience `api://AzureADTokenExchange`. Aucun secret client n’est requis.

L’exportateur utilise le rôle System Customizer dans DEV et le rôle Vindilog - Lecture versions dans TEST. Ce dernier doit contenir uniquement `prvReadSolution`. Vérifier les privilèges après création car Dataverse peut ajouter des droits par défaut. Le déploiement dans TEST reste associé à `Vindilog-ALM-Deploy` via `vindilog-test`. En cas de changement d’identité, vérifier le diagnostic OIDC, un export en mode `compare_only` et un contrôle `verify_only` sur une version déjà installée avant de retirer les anciens droits.

Après import, les flux cloud de catégorie 5 doivent retrouver leur état exporté. Le contrôle exige une ressource pour chaque flux actif. Un écart bloque le reçu et demande une vérification manuelle des connexions. Aucun flux métier n’est déclenché par ce contrôle.

## CI et contenu livré

Chaque push et demande de fusion déclenche les tests PowerShell et JavaScript, la compilation et les tests C# ainsi que les vérifications de la Code App. Les workflows Export et Deploy vérifient la réussite de la CI du commit exact de main. Attendre la fin de la CI avant de les lancer.

Le ZIP Managed provient de Dataverse. Le commit atteste la version des scripts exécutés. Il ne garantit pas que le code compilé en CI est installé dans DEV. Publier et vérifier les personnalisations dans DEV avant de préparer la livraison. Le choix 9 extrait les fichiers sous `Documents/Vindilog-Sauvegardes/Sources`. Comparer le dossier src à `solutions/<solution>`, examiner les valeurs d’environnement, les données et les secrets puis versionner uniquement les changements voulus.

L’analyse Microsoft Solution Checker est facultative. Configurer `VINDILOG_CHECKER_GEO` uniquement après validation de la région du service et des droits. Les nouvelles publications passent alors par Checker avant stockage. Une erreur d’analyse interrompt le job. Examiner le rapport pour les constats de qualité. Aucune politique de sévérité personnalisée n’est appliquée.

## Promotion et preuves

TEST est la seule cible initiale. Avant d’ajouter une étape, déclarer son URL HTTPS dans `targets` et son prédécesseur dans `predecessors` de `scripts/environments.json`. Pour UAT, utiliser `"predecessors": {"uat": "test"}`. Créer l’environnement GitHub vindilog-uat avec sa fédération OIDC et ses variables `DATAVERSE_APP_ID` et `DATAVERSE_TENANT_ID`. Prévoir séparément la lecture des versions par le job d’export.

1. Déployer le paquet en TEST. Relever l’identifiant de l’artefact `receipt-test-<id du paquet>-<exécution>` produit après les contrôles et le SHA-256 du ZIP interne indiqué dans le manifeste `release-<id du paquet>`.
2. Après validation fonctionnelle, renseigner la variable GitHub de destination `PROMOTE_UAT_VDL_ALMLAB` selon cet exemple fictif. Restreindre sa modification aux responsables habilités. Une variable modifiable par le développeur ne garantit pas une approbation indépendante.

```json
{
  "target": "uat",
  "targetUrl": "https://organisation.crm5.dynamics.com",
  "solution": "vdl_ALMLab",
  "artifactId": 123,
  "sha256": "<empreinte du ZIP interne>",
  "receiptId": 456,
  "expires": "<date future UTC au format ISO 8601>",
  "decision": "approved"
}
```

3. Utiliser le choix 7 avec le même identifiant de paquet. Le workflow vérifie aussi les promotions demandées hors menu. Les paquets sans manifeste sont réservés à TEST. Une version déjà présente est ignorée par le menu. Une vérification seule ne crée jamais de reçu d’import.
4. Tester les parcours applicatifs et les flux après import. Les contrôles automatiques de configuration ne simulent pas les interactions métier.

## Conservation et reprise

GitHub conserve les paquets jusqu’à 90 jours. Les choix 1 et 3 sauvegardent le conteneur GitHub et une fiche JSON dans `Documents/Vindilog-Sauvegardes/Artefacts`. Le choix 8 permet de réessayer après une panne locale. Pour les exports déclenchés directement depuis GitHub, utiliser aussi le choix 8. Protéger les copies comme les sources.

Comparer le SHA-256 du conteneur à la propriété `digest` et celui du ZIP Managed interne à `packageSHA256`. La copie locale ne prolonge pas la validité du manifeste ni du reçu sur GitHub. Un identifiant expiré ne peut plus être promu. Pour corriger une livraison, reprendre les sources vérifiées, appliquer le correctif dans DEV puis publier et tester une version supérieure.

### Incident après import

1. Suspendre les promotions en retirant les autorisations GitHub concernées. Vérifier les exécutions en cours et l’état réel de l’import dans Dataverse avant de relancer.
2. Conserver l’identifiant du paquet, les liens des exécutions, la version cible et le premier contrôle en échec. Une erreur de vérification peut survenir après une écriture réussie.
3. Si la version est installée, corriger les paramètres dans la cible et relancer `verify_only`. Cette vérification ne produit pas de reçu rétroactif. Pour une cible où l’import n’a pas eu lieu, sélectionner le même paquet avec le choix 2 et uniquement les destinations en échec.
4. En cas de régression, repartir des dernières sources validées et livrer un correctif de version supérieure. Le workflow ne demande aucune opération de suppression par Upgrade. Traiter les suppressions et restaurations de données séparément, avec inventaire des dépendances, sauvegarde vérifiée et autorisation explicite.
5. Consigner le délai de résolution, les cibles touchées et le test à ajouter avant de rétablir les promotions.

## Préparation des connexions

Lancer le choix 10 ou, depuis un clone déjà connecté à GitHub, utiliser la commande suivante avec un identifiant d’artefact encore valide.

```powershell
./scripts/Start-Deployment.ps1 -Action Preflight -Solution vdl_ALMLab -Targets test -ArtifactId 18216272051
```

Le contrôle GitHub `preflight_only` valide l’origine et le contenu du paquet, les prérequis et les paramètres. Il ne vérifie ni la progression de version ni l’approbation de promotion. Il ne lance aucun import et ne produit pas de reçu. Le mode `verify_only` sert à vérifier une version déjà installée. Les deux modes sont exclusifs.

### Résolution automatique

- Le menu utilise le profil PAC local. Le job utilise la fédération de l’identité de déploiement. Une connexion visible sur le PC peut être invisible sur le runner. Vérifier le partage et les autorisations du connecteur.
- Sans secret complet de solution, chaque référence reçoit l’unique connexion active visible pour son connecteur. Plusieurs références peuvent utiliser la même connexion. Si elles doivent utiliser des comptes différents, définir une règle pour chacune avant la première livraison.
- Dans chaque environnement GitHub `vindilog-<alias>`, le secret facultatif `VINDILOG_CONNECTIONS` contient les règles JSON ci-dessous. En local, la variable de processus du même nom joue ce rôle. Les clés désignent le dernier segment du connecteur cible ou le couple nom unique de solution et nom logique de référence.
- Une règle spécifique prime sur la règle commune. Une règle désignant un compte absent ou déconnecté bloque la résolution. Aucun remplacement automatique dans ce cas. Le mode interactif du choix 6 permet de départager les connexions et de préparer un secret complet. Les secrets GitHub existants ne sont jamais lus par le PC.

```json
{
  "shared_commondataserviceforapps": "id-connexion-metier",
  "MaSolution.vdl_referencecomptable": "id-connexion-comptabilite"
}
```

Dans GitHub, sans secret complet, le JSON temporaire ne fournit que les associations. Les variables obligatoires sans valeur cible ni défaut bloquent le contrôle. Les valeurs facultatives ne sont pas copiées depuis DEV. Le mode `required` exige un secret complet et `native` utilise les associations déjà présentes dans Dataverse. Un secret complet reste prioritaire en mode auto et doit être mis à jour si le schéma évolue. Sa validation porte sur la structure et les identifiants de connecteur. L’import reste le contrôle des droits effectifs.

### Connexions manquantes et reprise

Le rapport regroupe les références manquantes et ambiguës. Autoriser les connexions OAuth dans Power Apps, vérifier les partages, puis relancer avec le même identifiant GitHub. Le menu peut ouvrir Power Apps et actualiser l’ensemble en une seule fois. Le runner ne pose aucune question.

La création automatique est limitée à Microsoft Dataverse avec `pac connection create`. Elle est désactivée par défaut et exclue des contrôles seuls. Pour l’autoriser lors d’un véritable déploiement en mode auto sans secret de solution, activer `provision_dataverse` et définir le secret d’environnement `VINDILOG_DATAVERSE_RUNTIME` contenant les propriétés JSON `url`, `tenantId`, `applicationId` et `clientSecret`. Employer une identité métier dédiée et un runner isolé, car PAC reçoit le secret comme argument de processus. Ne jamais utiliser les identités d’export ou de déploiement pour les flux. Vérifier l’absence de connexion existante non partagée avant d’activer cette option. Le script effectue une seule tentative, puis relit les connexions. La création peut persister même si l’import est ensuite bloqué. Aucun autre connecteur n’est créé automatiquement.

Pour une simulation locale sur un ZIP déjà vérifié, PowerShell 7.4 et PAC authentifié suffisent pour la partie connexions. Le script suivant ne crée aucun fichier sans `-OutputFile` et ne vérifie pas les valeurs Dataverse à lui seul.

```powershell
./scripts/Test-DeploymentReadiness.ps1 -Path ./MaSolution_managed.zip -Solution MaSolution -Target test -ArtifactId 0
```

## Accès du principal de déploiement

Le choix 11 se lance localement avec GitHub CLI, PAC et Azure CLI connectés au bon tenant. Le compte local doit pouvoir lire les variables GitHub, l’application Entra et les utilisateurs applicatifs Dataverse, puis lire les permissions via la vue d'administration Power Apps de la cible et partager ses connexions. Si cette vue est inaccessible, le contrôle s'arrête avant attribution. Le script lit DATAVERSE_APP_ID dans l’environnement GitHub puis le dépôt, avec le même repli TEST que le workflow Vindilog. Pour toute nouvelle cible, configurer la variable dans son environnement GitHub.

Après sélection d’un artefact et de la cible, le menu affiche l’application, son ID objet et les connexions actives résolues via le compte local. Vérifier que le compte associé à chaque connexion convient à l’exécution des flux. Les règles locales VINDILOG_CONNECTIONS permettent de lever les ambiguïtés. Le choix 11 ne lit pas le contenu des secrets GitHub. Vérifier la cohérence avec les éventuels paramètres explicites du choix 6.

- Par défaut, la commande suivante audite les droits directs. Le menu interactif propose une confirmation groupée par cible.

```powershell
.\scripts\Start-Deployment.ps1 -Action Access -Targets test -Solution VincentAiTest -ArtifactId 17900656691
```

- Remplacer le paramètre ArtifactId par `-LocalPackage 'C:\archives\VincentAiTest_managed.zip'` pour auditer un ZIP privé sans le publier. Ce mode reste en lecture seule.
- Pour automatiser le partage après revue, ajouter `-ApplyAccessTo <ID-application-Entra>` à la commande avec artefact et cible unique. Exécuter sur le poste du propriétaire, jamais dans un runner public. Cette opération autorise le principal à utiliser les connexions résolues avec les droits du compte connecté. Elle ne partage aucune connexion absente ou ambiguë. Le script ajoute uniquement CanView, relit les droits et conserve les attributions existantes. Aucun consentement OAuth ni nouveau rôle administrateur.
- En cas d’échec partiel, les droits déjà accordés restent actifs. Vérifier les connexions signalées, reprendre le même artefact et contrôler avec le choix 10. Si le service refuse le partage, contrôler la page Connexions de Power Automate et les restrictions du connecteur. Une attribution directe ne prouve ni la visibilité PAC ni le fonctionnement du flux.
- Pour retirer l’accès, le propriétaire peut ouvrir la connexion dans Power Automate, sélectionner Partager et retirer uniquement le principal ajouté. Le client appelle l’API Power Apps de gestion des permissions, dont le contrat peut évoluer. [Partage OAuth avec un principal de service](https://learn.microsoft.com/fr-fr/power-apps/maker/data-platform/create-connection-reference).
