# Vindilog · CI/CD Power Platform

La CI exécute les tests PowerShell sur chaque push et pull request. Les deux opérations Dataverse sont manuelles sur main. La solution provient de Dataverse DEV. Une modification de code dans Git ne met pas à jour DEV automatiquement.

## Utilisation

Dans PowerShell 7 à la racine du dépôt, avec GitHub CLI installé, lancer `./scripts/Deploy-Test.ps1 -Export`. Choisir la source et confirmer. Le processus peut ajouter des composants existants à la solution non gérée avant de produire le ZIP Managed. Attendre le succès de l’export dans GitHub Actions.

Lancer ensuite `./scripts/Deploy-Test.ps1`. Sélectionner le paquet, saisir les alias cibles séparés par des virgules et confirmer. Chaque cible a sa propre exécution. Vérifier chaque résultat dans Actions. Pour une autre solution, fournir son nom unique avec `-Solution NomUnique` aux deux commandes.

## Configuration

- Modifier `scripts/environments.json` pour ajouter des alias en minuscules. La source et la cible doivent être distinctes. Les deux workflows partagent l’identité fédérée et l’environnement GitHub vindilog-test existants. Accorder à l’application les droits Dataverse nécessaires avant d’ajouter une organisation. Réserver cette configuration aux environnements de même niveau de confiance.
- Pour les connexions et variables, générer un modèle avec `pac solution create-settings --solution-zip VincentAiTest_managed.zip --settings-file deployment.json` hors du dépôt. Renseigner les deux tableaux ConnectionReferences et EnvironmentVariables avec les identifiants de connexions existantes et les valeurs de destination. Stocker le JSON dans un secret GitHub de vindilog-test nommé `DEPLOY_TEST_VINCENTAITEST` (format DEPLOY_CIBLE_SOLUTION). Sans secret, l’import utilise le comportement standard de Dataverse. Les connexions doivent déjà être autorisées.
- Une dépendance externe versionnée exige ici une solution gérée de version au moins égale sur la cible. Cette règle conservatrice ne garantit pas la présence de chaque composant. Les contrôles natifs d’import restent actifs. Les dépendances internes ou illisibles bloquent l’export.
- Tests hors ligne avec `./scripts/Resolve-SolutionDependencies.ps1 -SelfTest` et `./tests/Test-Cicd.ps1`.
