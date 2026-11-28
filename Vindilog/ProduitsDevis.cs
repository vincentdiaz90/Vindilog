
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using Vindilog.Plugins.Common;
using Vindilog.Plugins.Common.Calcul;

namespace Vindilog.Plugins
{
    public partial class ProduitDevis : BasePlugin
    {
        // =====================================================
        // 1. ENREGISTREMENT DES ÉVÉNEMENTS
        // =====================================================

        public ProduitDevis(
            string unsecureConfig,
            string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            // CREATE - PreValidation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreValidation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = CreatePreValidation
            });

            // UPDATE - PreValidation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreValidation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = UpdatePreValidation
            });

            // CREATE - PreOperation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = CreatePreOperation
            });

            // UPDATE - PreOperation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = UpdatePreOperation
            });

            // CREATE - PostOperation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = UpdateParentTotals
            });

            // UPDATE - PostOperation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = UpdateParentTotals
            });

            // DELETE - PostOperation
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Delete,
                EntityName = EntityNames.ProduitDevis,
                PluginAction = UpdateParentTotals
            });
        }


        // =====================================================
        // 2. CORRESPONDANCE DES CHAMPS PRODUIT
        // =====================================================

        private static readonly Dictionary<string, string>
            ChampsProduitDevis = new Dictionary<string, string>
        {
            {
                "vdl_coutrevient",
                "vdl_coutrevientunitaire"
            },
            {
                "vdl_prixhtunitaire",
                "vdl_prixbaseht"
            }
        };


        // =====================================================
        // 3. PREVALIDATION
        // =====================================================

        private void CreatePreValidation(
            IServiceProvider serviceProvider)
        {
            var localContext =
                new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            TraceCalcul.Contexte(localContext.TracingService, context);

            Entity target = Commun.GetTarget(context);

            if (target == null ||
                target.LogicalName != EntityNames.ProduitDevis)
                return;

            ValiderDonnees(target);
        }


        private void UpdatePreValidation(
            IServiceProvider serviceProvider)
        {
            var localContext =
                new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            TraceCalcul.Contexte(localContext.TracingService, context);

            Entity target = Commun.GetTarget(context);

            if (target == null ||
                target.LogicalName != EntityNames.ProduitDevis)
                return;

            Entity preImage = LireEtatLigne(localContext.OrganizationService, target,
                Commun.GetPreImage(context), localContext.TracingService);

            ValiderDonnees(target, preImage);
        }


        // =====================================================
        // 4. RÈGLES DE VALIDATION
        // =====================================================

        private void ValiderDonnees(
            Entity target,
            Entity preImage = null)
        {
            // Produit : nouvelle valeur ou valeur existante.
            EntityReference produitRef =
                target.Contains("vdl_produitid")
                    ? target.GetAttributeValue<EntityReference>(
                        "vdl_produitid")
                    : preImage?.GetAttributeValue<EntityReference>(
                        "vdl_produitid");

            // Le produit reste obligatoire.
            if (produitRef == null)
            {
                throw new InvalidPluginExecutionException(
                    "Vous devez sélectionner un produit."
                );
            }

            if (produitRef.LogicalName != Vindilog.Plugins.Common.EntityNames.Produit)
            {
                throw new InvalidPluginExecutionException(
                    "La référence du produit est invalide."
                );
            }

            // La quantité est facultative.
            decimal? quantite =
                target.Contains("vdl_quantite")
                    ? target.GetAttributeValue<decimal?>(
                        "vdl_quantite")
                    : preImage?.GetAttributeValue<decimal?>(
                        "vdl_quantite");

            // Si renseignée, elle ne peut pas être négative.
            if (quantite.HasValue && quantite.Value < 0m)
            {
                throw new InvalidPluginExecutionException(
                    "La quantité ne peut pas être négative."
                );
            }
        }


        // =====================================================
        // 5. CREATE - PREOPERATION
        // =====================================================

        private void CreatePreOperation(
            IServiceProvider serviceProvider)
        {
            var localContext =
                new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            TraceCalcul.Contexte(localContext.TracingService, context);
            var service = localContext.OrganizationService;

            Entity target = Commun.GetTarget(context);

            if (target == null ||
                target.LogicalName != EntityNames.ProduitDevis)
                return;

            // 1. Vérifier les données.
            ValiderDonnees(target);

            // 2. Récupérer le produit sélectionné.
            EntityReference produitRef =
                target.GetAttributeValue<EntityReference>(
                    "vdl_produitid");

            // 3. Initialiser les deux prix unitaires.
            InitialisationProduit.Appliquer(
                service,
                target,
                produitRef,
                ChampsProduitDevis
            );

            // 4. Calculer les montants selon la quantité.
            TraceCalcul.DiagnosticLigne(localContext.TracingService, target, null);
            TraceCalcul.Etape(localContext.TracingService, "VerifierDevise", target, () => VerifierDevise(service, target));
            TraceCalcul.Etape(localContext.TracingService, "CalculerTotauxBase", target, () => CalculerTotauxBase(target));
            TraceCalcul.Etape(localContext.TracingService, "CalculerPrixAppliques", target, () => CalculerPrixAppliques(target));
            TracerIndicateurRemise(localContext.TracingService, target);
            TraceCalcul.Etape(localContext.TracingService, "CalculerMarges", target, () => CalculerMarges(target));
            TraceCalcul.Etape(localContext.TracingService, "InitialiserTaxe", target, () => InitialiserTaxe(service, target));
            TraceCalcul.Etape(localContext.TracingService, "CalculerTaxeEtTTC", target, () => CalculerTaxeEtTTC(target));
        }


        // =====================================================
        // 6. UPDATE - PREOPERATION
        // =====================================================

        private void UpdatePreOperation(
            IServiceProvider serviceProvider)
        {
            var localContext =
                new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            TraceCalcul.Contexte(localContext.TracingService, context);
            var service = localContext.OrganizationService;

            Entity target = Commun.GetTarget(context);

            if (target == null ||
                target.LogicalName != EntityNames.ProduitDevis)
                return;

            // 1. Récupérer les anciennes valeurs.
            Entity preImage = LireEtatLigne(service, target,
                Commun.GetPreImage(context), localContext.TracingService);

            // 2. Vérifier les données.
            ValiderDonnees(target, preImage);

            // 3. Si le produit a changé, réinitialiser
            // les prix unitaires depuis le catalogue.
            var ancienProduit = preImage.GetAttributeValue<EntityReference>("vdl_produitid");
            var nouveauProduit = target.Contains("vdl_produitid")
                ? target.GetAttributeValue<EntityReference>("vdl_produitid") : ancienProduit;
            if (ancienProduit == null || nouveauProduit.Id != ancienProduit.Id)
            {
                EntityReference produitRef =
                    target.GetAttributeValue<EntityReference>(
                        "vdl_produitid");

                InitialisationProduit.Appliquer(
                    service,
                    target,
                    produitRef,
                    ChampsProduitDevis
                );
            }

            TraceCalcul.Etape(localContext.TracingService, "CompleterPrixUnitaires", target,
                () => CompleterPrixUnitaires(service, target, preImage, nouveauProduit, localContext.TracingService));

            // 4. Recalculer les totaux.
            TraceCalcul.DiagnosticLigne(localContext.TracingService, target, preImage);
            TraceCalcul.Etape(localContext.TracingService, "VerifierDevise", target, () => VerifierDevise(service, target, preImage));
            // Les champs absents du Target sont lus
            // depuis la PreImage.
            TraceCalcul.Etape(localContext.TracingService, "CalculerTotauxBase", target, () => CalculerTotauxBase(target, preImage));
            TraceCalcul.Etape(localContext.TracingService, "CalculerPrixAppliques", target, () => CalculerPrixAppliques(target, preImage));
            TracerIndicateurRemise(localContext.TracingService, target);
            TraceCalcul.Etape(localContext.TracingService, "CalculerMarges", target, () => CalculerMarges(target, preImage));
            TraceCalcul.Etape(localContext.TracingService, "InitialiserTaxe", target, () => InitialiserTaxe(service, target));
            TraceCalcul.Etape(localContext.TracingService, "CalculerTaxeEtTTC", target, () => CalculerTaxeEtTTC(target, preImage));
        }


        // =====================================================
        // 7. CALCUL DES MONTANTS DE BASE
        // =====================================================

        private void CalculerTotauxBase(
            Entity target,
            Entity preImage = null)
        {
            // 1. Récupérer la quantité actuelle.
            decimal? quantite =
                target.Contains("vdl_quantite")
                    ? target.GetAttributeValue<decimal?>(
                        "vdl_quantite")
                    : preImage?.GetAttributeValue<decimal?>(
                        "vdl_quantite");

            // 2. Quantité vide ou nulle :
            // effacer les montants calculés.
            if (!quantite.HasValue || quantite.Value == 0m)
            {
                EffacerTotauxBase(target);
                return;
            }

            // 3. Récupérer le coût de revient unitaire.
            Money coutUnitaire =
                target.Contains("vdl_coutrevientunitaire")
                    ? target.GetAttributeValue<Money>(
                        "vdl_coutrevientunitaire")
                    : preImage?.GetAttributeValue<Money>(
                        "vdl_coutrevientunitaire");

            // 4. Récupérer le prix catalogue HT unitaire.
            Money prixUnitaire =
                target.Contains("vdl_prixbaseht")
                    ? target.GetAttributeValue<Money>(
                        "vdl_prixbaseht")
                    : preImage?.GetAttributeValue<Money>(
                        "vdl_prixbaseht");

            // 5. Vérifier les données nécessaires.
            if (coutUnitaire == null || prixUnitaire == null)
            {
                EffacerTotauxBase(target);
                return;
            }

            // 6. Effectuer les deux calculs.
            var resultats = CalculLigne.CalculerTotauxBase(
                quantite.Value,
                coutUnitaire.Value,
                prixUnitaire.Value
            );

            target["vdl_coutrevienttotal"] =
                new Money(resultats.CoutRevientTotal);

            target["vdl_prixbaseglobalht"] =
                new Money(resultats.PrixCatalogueTotalHT);          
        }


        private void CalculerPrixAppliques(
            Entity target,
            Entity preImage = null)
        {
            // Indicateur dérivé, jamais une commande activant/désactivant la remise.
            target["vdl_isremise"] = false;
            // 1. Récupérer la quantité.
            decimal? quantite = target.Contains("vdl_quantite")
                ? target.GetAttributeValue<decimal?>("vdl_quantite")
                : preImage?.GetAttributeValue<decimal?>("vdl_quantite");

            // 2. Récupérer le mode de remise.
            // true = pourcentage ; false = valeur.
            bool isRemiseEnPourcentage = target.Contains("vdl_isremiseen")
                ? target.GetAttributeValue<bool>("vdl_isremiseen")
                : preImage?.GetAttributeValue<bool>("vdl_isremiseen") ?? false;

            string champSaisie = isRemiseEnPourcentage ? "vdl_remisepourcentage" : "vdl_remisevaleur";
            decimal? saisie = target.Contains(champSaisie)
                ? target.GetAttributeValue<decimal?>(champSaisie)
                : preImage?.GetAttributeValue<decimal?>(champSaisie);
            if (saisie < 0m || (isRemiseEnPourcentage && saisie > 100m))
                throw new InvalidPluginExecutionException("La remise doit être positive et son pourcentage ne peut pas dépasser 100.");

            // 3. Sans quantité, les calculs sont impossibles.
            if (!quantite.HasValue || quantite.Value == 0m)
            {
                target["vdl_prixbasehtaffecte"] = null;
                target["vdl_prixbaseglobalhtaffecte"] = null;

                // Effacer uniquement la représentation calculée
                // de la remise, pas celle saisie par le commercial.
                if (isRemiseEnPourcentage)
                    target["vdl_remisevaleur"] = null;
                else
                    target["vdl_remisepourcentage"] = null;

                return;
            }

            // 4. Récupérer le total catalogue HT.
            Money prixCatalogue = target.Contains("vdl_prixbaseglobalht")
                ? target.GetAttributeValue<Money>("vdl_prixbaseglobalht")
                : preImage?.GetAttributeValue<Money>("vdl_prixbaseglobalht");

            if (prixCatalogue == null)
            {
                target["vdl_prixbasehtaffecte"] = null;
                target["vdl_prixbaseglobalhtaffecte"] = null;
                return;
            }

            // 5. Récupérer la remise saisie selon le mode.
            string champRemise = isRemiseEnPourcentage
                ? "vdl_remisepourcentage"
                : "vdl_remisevaleur";

            // Les deux champs sont de type Décimal dans Dataverse.
            decimal? remiseSaisie = target.Contains(champRemise)
                ? target.GetAttributeValue<decimal?>(champRemise)
                : preImage?.GetAttributeValue<decimal?>(champRemise);

            // 6. Calculer la remise et les prix appliqués.
            try
            {
                decimal remiseValeur = 0m;

                if (remiseSaisie.HasValue)
                {
                    var resultatRemise = CalculRemise.Calculer(
                        prixCatalogue.Value,
                        isRemiseEnPourcentage,
                        remiseSaisie.Value
                    );

                    remiseValeur = resultatRemise.Valeur;

                    // Renseigner uniquement la valeur calculée.
                    if (isRemiseEnPourcentage)
                    {
                        target["vdl_remisevaleur"] =
                            resultatRemise.Valeur;
                    }
                    else
                    {
                        target["vdl_remisepourcentage"] =
                            resultatRemise.Pourcentage;
                    }
                }
                else
                {
                    // Pas de remise saisie : ne pas conserver
                    // une ancienne valeur calculée.
                    if (isRemiseEnPourcentage)
                        target["vdl_remisevaleur"] = null;
                    else
                        target["vdl_remisepourcentage"] = null;
                }

                // 7. Calculer les prix réellement appliqués.
                var prixAppliques = CalculLigne.CalculerPrixApplique(
                    quantite.Value,
                    prixCatalogue.Value,
                    remiseValeur
                );

                // 8. Affecter les résultats à Dataverse.
                target["vdl_prixbasehtaffecte"] =
                    new Money(prixAppliques.PrixAppliqueHTUnitaire);

                target["vdl_prixbaseglobalhtaffecte"] =
                    new Money(prixAppliques.TotalAppliqueHT);
                target["vdl_isremise"] =
                    prixCatalogue.Value > prixAppliques.TotalAppliqueHT;
            }
            catch (ArgumentException ex)
            {
                throw new InvalidPluginExecutionException(
                    "Calcul de la remise impossible : " + ex.Message,
                    ex
                );
            }
        }


        // =====================================================
        // 8. EFFACEMENT DES MONTANTS CALCULÉS
        // =====================================================

        private static void TracerIndicateurRemise(ITracingService trace, Entity target)
        {
            trace?.Trace("[RemiseLigne] vdl_isremise={0}; HT catalogue={1}; HT applique={2}. Valeur affectee au Target PreOperation; remise globale exclue.",
                target.GetAttributeValue<bool>("vdl_isremise"),
                TraceCalcul.Valeur(target.GetAttributeValue<Money>("vdl_prixbaseglobalht")),
                TraceCalcul.Valeur(target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte")));
        }

        private void EffacerTotauxBase(Entity target)
        {
            target["vdl_coutrevienttotal"] = null;
            target["vdl_prixbaseglobalht"] = null;
        }


        private void CalculerMarges(
            Entity target,
            Entity preImage = null)
        {
            // 1. Récupérer la quantité.
            decimal? quantite = target.Contains("vdl_quantite")
                ? target.GetAttributeValue<decimal?>("vdl_quantite")
                : preImage?.GetAttributeValue<decimal?>("vdl_quantite");

            // 2. Sans quantité, vider les marges.
            if (!quantite.HasValue || quantite.Value == 0m)
            {
                target["vdl_margehtunitaire"] = null;
                target["vdl_margeht"] = null;
                return;
            }

            // 3. Récupérer les montants nécessaires.
            Money prixAppliqueUnitaire =
                target.Contains("vdl_prixbasehtaffecte")
                    ? target.GetAttributeValue<Money>("vdl_prixbasehtaffecte")
                    : preImage?.GetAttributeValue<Money>("vdl_prixbasehtaffecte");

            Money coutUnitaire =
                target.Contains("vdl_coutrevientunitaire")
                    ? target.GetAttributeValue<Money>("vdl_coutrevientunitaire")
                    : preImage?.GetAttributeValue<Money>("vdl_coutrevientunitaire");

            Money totalApplique =
                target.Contains("vdl_prixbaseglobalhtaffecte")
                    ? target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte")
                    : preImage?.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte");

            Money coutTotal =
                target.Contains("vdl_coutrevienttotal")
                    ? target.GetAttributeValue<Money>("vdl_coutrevienttotal")
                    : preImage?.GetAttributeValue<Money>("vdl_coutrevienttotal");

            // 4. Vérifier que tous les montants sont disponibles.
            if (prixAppliqueUnitaire == null ||
                coutUnitaire == null ||
                totalApplique == null ||
                coutTotal == null)
            {
                target["vdl_margehtunitaire"] = null;
                target["vdl_margeht"] = null;
                return;
            }

            // 5. Effectuer les calculs.
            var resultats = CalculLigne.CalculerMarges(
                prixAppliqueUnitaire.Value,
                coutUnitaire.Value,
                totalApplique.Value,
                coutTotal.Value
            );

            // 6. Affecter les résultats.
            target["vdl_margehtunitaire"] =
                new Money(resultats.MargeHTUnitaire);

            target["vdl_margeht"] =
                new Money(resultats.MargeHT);
        }


        private void InitialiserTaxe(
            IOrganizationService service,
            Entity target)
        {
            // 1. Vérifier si le code taxe est présent dans Target.
            if (!target.Contains("vdl_codetaxeid"))
                return;

            // 2. Récupérer le code taxe sélectionné.
            EntityReference taxeRef =
                target.GetAttributeValue<EntityReference>(
                    "vdl_codetaxeid"
                );

            // 3. Si le code taxe est supprimé,
            // vider les champs qui en dépendent.
            if (taxeRef == null)
            {
                target["vdl_tauxtaxeapplique"] = null;
                target["vdl_taxe"] = null;
                target["vdl_prixttc"] = null;
                return;
            }

            // 4. Récupérer le code taxe depuis Dataverse.
            Entity codeTaxe = service.Retrieve(
                taxeRef.LogicalName,
                taxeRef.Id,
                new ColumnSet("vdl_montant")
            );

            // 5. Lire le taux de taxe.
            decimal? taux = codeTaxe.GetAttributeValue<decimal?>(
                "vdl_montant"
            );

            // 6. Vérifier que le taux est renseigné.
            if (!taux.HasValue)
            {
                throw new InvalidPluginExecutionException(
                    "Le code taxe sélectionné ne possède pas de taux."
                );
            }

            // 7. Affecter le taux à la ligne de devis.
            target["vdl_tauxtaxeapplique"] = taux.Value;
        }


        private void CalculerTaxeEtTTC(
            Entity target,
            Entity preImage = null)
        {
            // 1. Récupérer le total HT appliqué.
            Money totalHT = target.Contains("vdl_prixbaseglobalhtaffecte")
                ? target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte")
                : preImage?.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte");

            // 2. Récupérer le code taxe.
            EntityReference codeTaxe = target.Contains("vdl_codetaxeid")
                ? target.GetAttributeValue<EntityReference>("vdl_codetaxeid")
                : preImage?.GetAttributeValue<EntityReference>("vdl_codetaxeid");

            // 3. Sans code taxe ou sans total HT,
            // effacer les montants calculés.
            if (codeTaxe == null || totalHT == null)
            {
                target["vdl_taxe"] = null;
                target["vdl_prixttc"] = null;
                return;
            }

            // 4. Récupérer le taux appliqué.
            decimal? taux = target.Contains("vdl_tauxtaxeapplique")
                ? target.GetAttributeValue<decimal?>("vdl_tauxtaxeapplique")
                : preImage?.GetAttributeValue<decimal?>("vdl_tauxtaxeapplique");

            if (!taux.HasValue)
            {
                target["vdl_taxe"] = null;
                target["vdl_prixttc"] = null;
                return;
            }

            // 5. Calculer la taxe et le TTC.
            var resultats = CalculLigne.CalculerTaxe(
                totalHT.Value,
                taux.Value
            );

            // 6. Enregistrer les résultats.
            target["vdl_taxe"] = new Money(resultats.Taxe);
            target["vdl_prixttc"] = new Money(resultats.PrixTTC);
        }


        // =====================================================
        // 9. POSTOPERATION - TOTAUX DU DEVIS
        // =====================================================

        private void UpdateParentTotals(
            IServiceProvider serviceProvider)
        {
            var localContext =
                new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            TraceCalcul.Contexte(localContext.TracingService, context);
            var service = localContext.OrganizationService;
            var parents = new HashSet<Guid>();
            localContext.Trace("[Consolidation] DEBUT UpdateParentTotals (PostOperation).");
            var preImage = Commun.GetPreImage(context);
            var target = Commun.GetTarget(context);
            if (context.MessageName == MessageNames.Update || context.MessageName == MessageNames.Delete)
            {
                if (preImage == null)
                {
                    localContext.Trace("[Consolidation] ARRET : PreImage 'Image' absente.");
                    throw new InvalidPluginExecutionException("La PreImage 'Image' est requise pour consolider les devis.");
                }
                localContext.Trace("[Consolidation] Ancien parent (PreImage)=" +
                    (preImage.Contains("vdl_devisid") ? TraceCalcul.Valeur(preImage["vdl_devisid"]) : "ABSENT (colonne omise ou ancien parent vide)"));
                AjouterParent(parents, preImage.GetAttributeValue<EntityReference>("vdl_devisid"));
            }
            if (context.MessageName != MessageNames.Delete)
            {
                // Une valeur explicitement vidée ne doit pas être remplacée par l'ancienne.
                EntityReference parent;
                if (target != null && target.Contains("vdl_devisid"))
                {
                    parent = target.GetAttributeValue<EntityReference>("vdl_devisid");
                    localContext.Trace("[Consolidation] Parent courant (Target)=" + TraceCalcul.Valeur(parent));
                }
                else
                {
                    localContext.Trace("[Consolidation] Lecture du parent courant sur la ligne enregistrée.");
                    var ligne = service.Retrieve(EntityNames.ProduitDevis, context.PrimaryEntityId,
                        new ColumnSet("vdl_devisid"));
                    parent = ligne.GetAttributeValue<EntityReference>("vdl_devisid");
                    localContext.Trace("[Consolidation] Parent courant (base)=" + TraceCalcul.Valeur(parent));
                }
                AjouterParent(parents, parent);
            }
            // Ordre stable lorsque deux devis sont concernés.
            var ids = new List<Guid>(parents);
            ids.Sort();
            localContext.Trace("[Consolidation] Parents concernés : " + string.Join(",", ids));
            if (ids.Count == 0)
                localContext.Trace("[Consolidation] AUCUNE ECRITURE : aucun devis parent identifié.");
            foreach (var id in ids) Devis.Recalculer(service, id, localContext.TracingService);
            localContext.Trace("[Consolidation] FIN UpdateParentTotals.");
        }

        private static void AjouterParent(HashSet<Guid> parents, EntityReference parent)
        {
            if (parent == null) return;
            if (parent.LogicalName != EntityNames.Devis || parent.Id == Guid.Empty)
                throw new InvalidPluginExecutionException("La référence du devis est invalide.");
            parents.Add(parent.Id);
        }

        private static readonly string[] ChampsEtatLigne = {
            "vdl_produitid", "vdl_devisid", "transactioncurrencyid", "vdl_quantite",
            "vdl_coutrevientunitaire", "vdl_prixbaseht", "vdl_isremiseen",
            "vdl_remisepourcentage", "vdl_remisevaleur", "vdl_codetaxeid", "vdl_tauxtaxeapplique"
        };

        private static Entity LireEtatLigne(IOrganizationService service, Entity target,
            Entity image, ITracingService trace)
        {
            // Une colonne absente d'une image ne prouve pas qu'elle est vide en base.
            // Lire les données persistées avant toute décision d'initialisation/effacement.
            if (image != null && ChampsEtatLigne.All(image.Contains)) return image;
            trace?.Trace("[Initialisation] Image absente/incomplète : lecture de la ligne {0} en base.", target.Id);
            return service.Retrieve(EntityNames.ProduitDevis, target.Id, new ColumnSet(ChampsEtatLigne));
        }

        private static void CompleterPrixUnitaires(IOrganizationService service, Entity target,
            Entity etat, EntityReference produit, ITracingService trace)
        {
            var manquants = new Dictionary<string, string>();
            foreach (var correspondance in ChampsProduitDevis)
            {
                string champ = correspondance.Value;
                var fourni = target.GetAttributeValue<Money>(champ);
                if (fourni != null) continue;
                var conserve = etat.GetAttributeValue<Money>(champ);
                if (conserve != null)
                {
                    // Ces prix sont des copies serveur : un NULL de l'UX ne doit pas les effacer.
                    if (target.Contains(champ))
                    {
                        target[champ] = new Money(conserve.Value);
                        trace?.Trace("[Initialisation] {0}: NULL reçu ignoré, prix enregistré conservé.", champ);
                    }
                }
                else manquants.Add(correspondance.Key, champ);
            }
            if (manquants.Count == 0) return;
            trace?.Trace("[Initialisation] Produit {0}: copie des seuls prix manquants [{1}].",
                produit.Id, string.Join(",", manquants.Values));
            // Reprendre le mapping historique Produit -> ProduitDevis, sans écraser un prix existant.
            // Si le catalogue est incomplet, Appliquer lève une erreur au lieu d'enregistrer des totaux vides.
            InitialisationProduit.Appliquer(service, target, produit, manquants);
        }

        private static void VerifierDevise(IOrganizationService service, Entity target, Entity preImage = null)
        {
            var parent = target.Contains("vdl_devisid")
                ? target.GetAttributeValue<EntityReference>("vdl_devisid")
                : preImage?.GetAttributeValue<EntityReference>("vdl_devisid");
            if (parent == null) return;
            if (parent.LogicalName != EntityNames.Devis)
                throw new InvalidPluginExecutionException("La référence du devis est invalide.");
            var devis = service.Retrieve(EntityNames.Devis, parent.Id, new ColumnSet("transactioncurrencyid"));
            var deviseParent = devis.GetAttributeValue<EntityReference>("transactioncurrencyid");
            var deviseLigne = target.Contains("transactioncurrencyid")
                ? target.GetAttributeValue<EntityReference>("transactioncurrencyid")
                : preImage?.GetAttributeValue<EntityReference>("transactioncurrencyid");
            if (deviseParent == null || (deviseLigne != null && deviseLigne.Id != deviseParent.Id))
                throw new InvalidPluginExecutionException("La devise de la ligne doit correspondre à celle du devis.");
            target["transactioncurrencyid"] = deviseParent;
        }
    }
}
