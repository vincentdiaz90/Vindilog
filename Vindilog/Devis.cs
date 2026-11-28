using System;
using System.Linq;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Vindilog.Plugins.Common.Calcul;

namespace Vindilog.Plugins
{
    public partial class Devis : BasePlugin
    {
        private static readonly ConfigurationTotauxParent Configuration = new ConfigurationTotauxParent(
            "vdl_devis", "vdl_produitdevis", "vdl_produitdevisid", "vdl_devisid",
            "vdl_quantite", "vdl_prixbaseglobalhtaffecte", "vdl_coutrevienttotal",
            "vdl_tauxtaxeapplique", "vdl_taxe");

        private static readonly string[] ChampsParent = {
            "transactioncurrencyid", "vdl_isremiseen", "vdl_remisepourcentage", "vdl_remisevaleur",
            "vdl_prixhtavantremise", "vdl_prixhtnet", "vdl_prixvente", "vdl_coutrevient",
            "vdl_taxe", "vdl_prixttc", "vdl_marge", "vdl_tauxmargepourcentage",
            "vdl_tauxmarquepourcentage", "vdl_tauxrentabilite"
        };

        public Devis(string unsecureConfig, string secureConfig) : base(unsecureConfig, secureConfig)
        {
            RegisteredEvents.Add(new PluginEvent { Stage = eStage.PreOperation,
                MessageName = MessageNames.Create, EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicCreatePreOp });
            RegisteredEvents.Add(new PluginEvent { Stage = eStage.PreOperation,
                MessageName = MessageNames.Update, EntityName = EntityNames.Devis,
                PluginAction = ExecutePluginLogicUpdatePreOp });
        }

        public void ExecutePluginLogicCreatePreOp(IServiceProvider serviceProvider)
        {
            using (var local = new LocalPluginContext<Entity>(serviceProvider))
            {
                TraceCalcul.Contexte(local.TracingService, local.PluginExecutionContext);
                var target = Commun.GetTarget(local.PluginExecutionContext);
                if (target == null || target.LogicalName != EntityNames.Devis) return;
                Calculer(local.OrganizationService, target, target, true, local.TracingService);
            }
        }

        public void ExecutePluginLogicUpdatePreOp(IServiceProvider serviceProvider)
        {
            using (var local = new LocalPluginContext<Entity>(serviceProvider))
            {
                TraceCalcul.Contexte(local.TracingService, local.PluginExecutionContext);
                var target = Commun.GetTarget(local.PluginExecutionContext);
                if (target == null || target.LogicalName != EntityNames.Devis) return;
                // Les autres modifications du devis ne nécessitent aucun calcul financier.
                if (!target.Attributes.Keys.Any(n => ChampsParent.Contains(n)))
                {
                    local.Trace("[Devis] AUCUN CALCUL : aucun champ financier surveillé dans le Target.");
                    return;
                }
                var courant = local.OrganizationService.Retrieve(EntityNames.Devis, target.Id, new ColumnSet(ChampsParent));
                foreach (var attribut in target.Attributes) courant[attribut.Key] = attribut.Value;
                Calculer(local.OrganizationService, courant, target, false, local.TracingService);
                local.Trace("[Devis] Calcul terminé : résultats affectés au Target PreOperation (persistance par Dataverse).");
            }
        }

        // Conservés pour compatibilité avec les anciennes étapes PostOperation : aucune écriture récursive.
        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider) { }
        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider) { }

        internal static void Recalculer(IOrganizationService service, Guid devisId, ITracingService trace = null)
        {
            trace?.Trace("[Devis] Recalcul parent {0}", devisId);
            var courant = service.Retrieve(EntityNames.Devis, devisId, new ColumnSet(ChampsParent));
            trace?.Trace("[Devis] Parent lu; devise={0}; HT enregistré={1}; TTC enregistré={2}",
                TraceCalcul.Valeur(courant.GetAttributeValue<EntityReference>("transactioncurrencyid")),
                TraceCalcul.Valeur(courant.GetAttributeValue<Money>("vdl_prixhtnet")),
                TraceCalcul.Valeur(courant.GetAttributeValue<Money>("vdl_prixttc")));
            var modification = new Entity(EntityNames.Devis, devisId);
            Calculer(service, courant, modification, false, trace);
            foreach (var nom in modification.Attributes.Keys.ToArray())
            {
                object ancien;
                courant.Attributes.TryGetValue(nom, out ancien);
                var nouveau = modification[nom];
                bool identique = ancien is Money a && nouveau is Money b
                    ? a.Value == b.Value : Equals(ancien, nouveau);
                if (identique) modification.Attributes.Remove(nom);
                else trace?.Trace("[Devis] Ecart {0}: enregistré={1}; calculé={2}",
                    nom, TraceCalcul.Valeur(ancien), TraceCalcul.Valeur(nouveau));
            }
            trace?.Trace("[Devis] Champs à mettre à jour=[{0}]", string.Join(",", modification.Attributes.Keys));
            if (modification.Attributes.Count > 0)
            {
                trace?.Trace("[Devis] DEBUT service.Update parent {0}", devisId);
                try
                {
                    service.Update(modification);
                    trace?.Trace("[Devis] SUCCES service.Update parent {0} (appel retourné sans erreur, transaction non encore confirmée).", devisId);
                }
                catch (Exception ex)
                {
                    trace?.Trace("[Devis] ECHEC service.Update parent {0}: {1}: {2}", devisId, ex.GetType().Name, ex.Message);
                    throw;
                }
            }
            else trace?.Trace("[Devis] AUCUNE ECRITURE : tous les totaux calculés sont identiques aux valeurs enregistrées.");
            trace?.Trace("[Devis] Fin recalcul parent {0}", devisId);
        }

        private static void Calculer(IOrganizationService service, Entity courant, Entity destination, bool creation, ITracingService trace)
        {
            try
            {
                bool pourcentage = courant.GetAttributeValue<bool>("vdl_isremiseen");
                decimal? saisie = courant.GetAttributeValue<decimal?>(pourcentage ? "vdl_remisepourcentage" : "vdl_remisevaleur");
                trace?.Trace("[Devis] Creation={0}; RemiseEnPourcentage={1}; Saisie={2}", creation, pourcentage, TraceCalcul.Valeur(saisie));
                var totaux = creation
                    ? CalculDocument.Calculer(new LigneDocument[0], pourcentage, saisie)
                    : ConsolidationParent.CalculerTotauxParent(service, courant.ToEntityReference(),
                        courant.GetAttributeValue<EntityReference>("transactioncurrencyid"), Configuration, pourcentage, saisie, trace);
                trace?.Trace("[Devis] HT avant={0}; Cout={1}; Remise={2}; HT net={3}; Taxe={4}; TTC={5}",
                    TraceCalcul.Valeur(totaux.HTAvantRemise), TraceCalcul.Valeur(totaux.Cout),
                    TraceCalcul.Valeur(totaux.RemiseValeur), TraceCalcul.Valeur(totaux.HTNet),
                    TraceCalcul.Valeur(totaux.Taxe), TraceCalcul.Valeur(totaux.TTC));
                Affecter(destination, "vdl_prixhtavantremise", totaux.HTAvantRemise);
                Affecter(destination, "vdl_coutrevient", totaux.Cout);
                Affecter(destination, "vdl_prixhtnet", totaux.HTNet);
                // Prix de vente HT final : même référence que la Custom API de rentabilité.
                Affecter(destination, "vdl_prixvente", totaux.HTNet);
                Affecter(destination, "vdl_taxe", totaux.Taxe);
                Affecter(destination, "vdl_prixttc", totaux.TTC);
                Affecter(destination, "vdl_marge", totaux.Marge);
                destination["vdl_tauxmargepourcentage"] = totaux.TauxMarge;
                destination["vdl_tauxmarquepourcentage"] = totaux.TauxMarque;
                destination["vdl_tauxrentabilite"] = totaux.TauxMarque;
                // Ne jamais remplacer la remise saisie ; seul son équivalent est calculé.
                destination[pourcentage ? "vdl_remisevaleur" : "vdl_remisepourcentage"] =
                    saisie.HasValue ? (pourcentage ? totaux.RemiseValeur : totaux.RemisePourcentage) : null;
            }
            catch (ArgumentException ex)
            {
                throw new InvalidPluginExecutionException("Calcul du devis impossible : " + ex.Message, ex);
            }
        }

        private static void Affecter(Entity destination, string champ, decimal? montant)
        {
            destination[champ] = montant.HasValue ? new Money(montant.Value) : null;
        }
    }
}
