using System;
using System.Collections.Generic;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Vindilog.Plugins.Common.Calcul
{
    public static class ConsolidationParent
    {
        public static TotauxDocument CalculerTotauxParent(
            IOrganizationService service, EntityReference parent,
            EntityReference devise, ConfigurationTotauxParent configuration,
            bool remiseEnPourcentage, decimal? remiseSaisie, ITracingService trace = null)
        {
            if (service == null || parent == null || configuration == null)
                throw new ArgumentNullException("Paramètres de consolidation manquants.");
            if (parent.Id == Guid.Empty || parent.LogicalName != configuration.TableParent)
                throw new ArgumentException("Parent incompatible avec la configuration.");
            var query = new QueryExpression(configuration.TableLigne)
            {
                ColumnSet = new ColumnSet(configuration.Quantite, configuration.MontantHT,
                    configuration.Cout, configuration.TauxTaxe, configuration.Taxe, "transactioncurrencyid"),
                PageInfo = new PagingInfo { Count = 5000, PageNumber = 1 }
            };
            query.Criteria.AddCondition(configuration.LookupParent, ConditionOperator.Equal, parent.Id);
            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.AddOrder(configuration.CleLigne, OrderType.Ascending);
            var lignes = new List<LigneDocument>();
            int ignorees = 0;
            int htAbsents = 0, coutsAbsents = 0, taxesAbsentes = 0, details = 0;
            trace?.Trace("[Consolidation] Requete table={0}; filtre {1}={2} ET statecode=0; HT={3}; Cout={4}; Taxe={5}",
                configuration.TableLigne, configuration.LookupParent, parent.Id,
                configuration.MontantHT, configuration.Cout, configuration.Taxe);
            while (true)
            {
                var page = service.RetrieveMultiple(query);
                trace?.Trace("[Consolidation] Parent={0}; Page={1}; Lignes lues={2}; MoreRecords={3}",
                    parent.Id, query.PageInfo.PageNumber, page.Entities.Count, page.MoreRecords);
                foreach (var entity in page.Entities)
                {
                    var quantite = entity.GetAttributeValue<decimal?>(configuration.Quantite);
                    if (details++ < 5)
                        trace?.Trace("[Consolidation] Ligne={0}; Quantite={1}; HT={2}; Cout={3}; Taux={4}; Taxe={5}",
                            entity.Id, TraceCalcul.Valeur(quantite),
                            TraceCalcul.Valeur(entity.GetAttributeValue<Money>(configuration.MontantHT)),
                            TraceCalcul.Valeur(entity.GetAttributeValue<Money>(configuration.Cout)),
                            TraceCalcul.Valeur(entity.GetAttributeValue<decimal?>(configuration.TauxTaxe)),
                            TraceCalcul.Valeur(entity.GetAttributeValue<Money>(configuration.Taxe)));
                    if (!quantite.HasValue || quantite.Value == 0m) { ignorees++; continue; }
                    if (quantite.Value < 0m)
                        throw new InvalidPluginExecutionException("Une ligne possède une quantité négative.");
                    var deviseLigne = entity.GetAttributeValue<EntityReference>("transactioncurrencyid");
                    if (devise == null || deviseLigne == null || devise.Id != deviseLigne.Id)
                        throw new InvalidPluginExecutionException("Les lignes et leur parent doivent avoir la même devise renseignée.");
                    if (entity.GetAttributeValue<Money>(configuration.MontantHT) == null) htAbsents++;
                    if (entity.GetAttributeValue<Money>(configuration.Cout) == null) coutsAbsents++;
                    if (entity.GetAttributeValue<Money>(configuration.Taxe) == null ||
                        !entity.GetAttributeValue<decimal?>(configuration.TauxTaxe).HasValue) taxesAbsentes++;
                    lignes.Add(new LigneDocument(
                        entity.GetAttributeValue<Money>(configuration.MontantHT)?.Value,
                        entity.GetAttributeValue<Money>(configuration.Cout)?.Value,
                        entity.GetAttributeValue<decimal?>(configuration.TauxTaxe),
                        entity.GetAttributeValue<Money>(configuration.Taxe)?.Value));
                }
                if (!page.MoreRecords) break;
                query.PageInfo.PageNumber++;
                query.PageInfo.PagingCookie = page.PagingCookie;
            }
            trace?.Trace("[Consolidation] Lignes incluses={0}; Quantité absente/zéro={1}", lignes.Count, ignorees);
            trace?.Trace("[Consolidation] Lignes incluses incompletes : HT absent={0}; Cout absent={1}; Taxe/taux absent={2}. Detail limite aux 5 premieres lignes.",
                htAbsents, coutsAbsents, taxesAbsentes);
            return CalculDocument.Calculer(lignes, remiseEnPourcentage, remiseSaisie);
        }
    }
}
