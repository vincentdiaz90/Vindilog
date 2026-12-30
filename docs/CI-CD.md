# Vindilog · Déployer une solution Power Platform

Depuis la racine du clone GitHub, ouvrir Windows PowerShell 5.1 ou PowerShell 7 et lancer `./scripts/Start-Deployment.ps1`. Utiliser Git, GitHub CLI récent (testé avec 2.108.0) et Power Platform CLI (testé avec 1.47.1 en français). Le menu utilise le dépôt origin et les workflows publiés sur main. Les modifications locales ne sont pas exportées depuis Git. La solution est lue dans Dataverse.

## Premier lancement

Le menu propose une connexion GitHub si nécessaire. Si la découverte PAC échoue, il propose une authentification Microsoft. Le profil PAC local sert à l'inventaire. Sur GitHub, les jobs utilisent leur propre identité fédérée Entra et l’environnement GitHub vindilog-test. Une autorisation accordée au développeur ne confère aucun droit supplémentaire au job.

| Choix | Comportement |
|---|---|
| 1 | Choisir une source et une solution non gérée. Choisir les cibles de référence pour le calcul de version. Après confirmation, appliquer la version, compléter ses dépendances dans DEV, exporter le ZIP Managed et suivre le job. |
| 2 | Choisir un export réussi et non expiré sur main. Sélectionner une ou plusieurs cibles par numéro, séparées par des virgules. |
| 3 | Choisir les cibles avant l’export. Exporter puis appuyer sur Entrée ou O pour conserver le nouvel artefact. N liste les exports précédents réussis et non expirés de la même solution, du plus récent au plus ancien. Sélectionner un numéro pour garder les mêmes destinations. 0 annule le déploiement et conserve le nouvel export sur GitHub. |
| 4 | Afficher les quinze dernières exécutions sur main et leurs liens. |
| 5 | Diagnostiquer en lecture seule les solutions, la version cible, les références visibles et les variables requises. |
| 6 | Préparer les paramètres pour un artefact et ses destinations sans importer. |
| 0 | Quitter. |

Chaque import demande confirmation. Les cibles sont traitées successivement et une erreur est signalée sans annuler les autres. Interrompre le terminal ne stoppe pas un job lancé. Vérifier l’historique avant de relancer. Les anciennes commandes `./scripts/Deploy-Test.ps1` et `./scripts/Deploy-Test.ps1 -Export` restent disponibles pour VincentAiTest.

## Connexions et variables

Le menu génère un modèle temporaire avec PAC et supprime les fichiers téléchargés à la fin de la lecture. Il recherche les connexions du connecteur correspondant en état Connected. Il propose un choix en cas d’ambiguïté et peut ouvrir Power Apps si une autorisation manque. Les consentements OAuth et le partage avec l’identité d’import restent à effectuer si nécessaires. Un connecteur personnalisé doit exister dans la cible.

Saisir les valeurs de destination demandées (saisie masquée). Après confirmation, le menu remplace le JSON complet dans le secret GitHub d’environnement `DEPLOY_<CIBLE>_<SOLUTION>`, par exemple `DEPLOY_TEST_VINCENTAITEST`. Il faut pouvoir lister et, pour la configuration, modifier les secrets de vindilog-test. Un secret existant est réutilisable sans lecture de son contenu. Relancer le choix 6 en cas de changement de schéma ou de connexion.

Le mode required exige ce secret. Le mode native, sur choix explicite, laisse Dataverse gérer les paramètres sans fichier. Le mode auto du workflow utilise le secret si disponible. Un import réussi ne garantit pas que les flux et connecteurs sont opérationnels.

## Version automatique

Les choix 1 et 3 comparent la version source aux cibles sélectionnées. Si aucune ne possède la solution ou si la source est déjà plus récente, la version est conservée. Sinon, le dernier nombre de la version cible la plus élevée augmente de 1. Le choix 1 ne déclenche aucun import.

GitHub relit les versions avant de modifier la solution non gérée. Un écart avec la prévision du menu interrompt le job. La mise à jour persiste même si l’export échoue ensuite ou si le déploiement est annulé. Le ZIP doit porter la version prévue. Les anciens artefacts restent inchangés. Si une cible les refuse, relancer le choix 3. Dans le workflow Export, cocher `preview` pour un calcul en lecture seule.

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

Le dépôt privé ne dispose pas de protection native de main lors de cette étape. Une personne pouvant modifier les workflows peut changer les contrôles. Les jobs DEV et TEST partagent encore l’environnement GitHub vindilog-test et l’identité Entra. Avant toute cible de production, créer des identités et relations fédérées distinctes, limiter les droits Dataverse, restreindre les branches autorisées et imposer une validation indépendante. Ne pas renommer l’environnement GitHub sans adapter la fédération.
