using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class ProduitOpportunite : BasePlugin
    {
        public ProduitOpportunite(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = ExecutePluginLogicCreatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = ExecutePluginLogicUpdatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = ExecutePluginLogicUpdatePostOp
            });
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Delete,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = ExecutePluginLogicDelete
            });
        }


        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider)
        {
            CalculTotauxOpportunite(serviceProvider);
        }

        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {
            CalculTotauxOpportunite(serviceProvider);
        }
        public void ExecutePluginLogicDelete(IServiceProvider serviceProvider)
        {
            CalculTotauxOpportunite(serviceProvider);
        }


        public void ExecutePluginLogicCreatePreOp(IServiceProvider serviceProvider)
        {
            CalculLigneCreate(serviceProvider);
        }

        public void ExecutePluginLogicUpdatePreOp(IServiceProvider serviceProvider)
        {
            CalculLigneUpdate(serviceProvider);
        }

        private void CalculLigneCreate(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (target.LogicalName != EntityNames.ProduitOpportunite)
                return;

            var produitRef = target.GetAttributeValue<EntityReference>("vdl_produitid");
            var opportuniteRef = target.GetAttributeValue<EntityReference>("vdl_opportuniteid");

            if (produitRef == null)
                throw new InvalidPluginExecutionException("Le produit est obligatoire.");

            if (opportuniteRef == null)
                throw new InvalidPluginExecutionException("L'opportunité est obligatoire.");

            var opportunite = service.Retrieve(
                opportuniteRef.LogicalName,
                opportuniteRef.Id,
                new ColumnSet(
                    "vdl_relationcode",
                    "vdl_naturerelationcode",
                    "transactioncurrencyid"
                )
            );

            var listePrix = GetListePrix(service, produitRef, opportunite);

            target["vdl_tarificationid"] = listePrix.ToEntityReference();

            var deviseRef =
                listePrix.GetAttributeValue<EntityReference>("transactioncurrencyid");

            if (deviseRef != null)
                target["transactioncurrencyid"] = deviseRef;

            var prixUnitaire =
                listePrix.GetAttributeValue<Money>("vdl_montantht")?.Value ?? 0m;

            target["vdl_prixunitaireht"] = new Money(prixUnitaire);

            var tauxTva =
                listePrix.GetAttributeValue<OptionSetValue>("vdl_tauxtvacode");

            if (tauxTva != null)
                target["vdl_tauxtvacode"] = tauxTva;

            GenererNomProduitOpportunite(service, target, produitRef, listePrix);

            CalculerMontants(target, null);
            
        }

        private void CalculLigneUpdate(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (target.LogicalName != EntityNames.ProduitOpportunite)
                return;

            if (target.Contains("vdl_produitid"))
            {
                throw new InvalidPluginExecutionException(
                    "Le produit ne peut pas être modifié après la création de la ligne."
                );
            }

            Entity preImage = null;

            if (context.PreEntityImages.Contains("Image"))
            {
                preImage = context.PreEntityImages["Image"];
            }
            else
            {
                preImage = service.Retrieve(
                    target.LogicalName,
                    target.Id,
                    new ColumnSet(
                        "vdl_prixunitaireht",
                        "vdl_quantite",
                        "vdl_tauxtvacode",
                        "vdl_istyperemise",
                        "vdl_remise",
                        "vdl_remisevaleur"
                    )
                );
            }

            CalculerMontants(target, preImage);
        }

        private Entity GetListePrix(
            IOrganizationService service,
            EntityReference produitRef,
            Entity opportunite)
        {
            var relation =
                opportunite.GetAttributeValue<OptionSetValue>("vdl_relationcode");

            var natureRelation =
                opportunite.GetAttributeValue<OptionSetValue>("vdl_naturerelationcode");

            var deviseRef =
                opportunite.GetAttributeValue<EntityReference>("transactioncurrencyid");

            var query = new QueryExpression("vdl_listeprix")
            {
                ColumnSet = new ColumnSet(
                    "vdl_listeprixid",
                    "vdl_nom",
                    "vdl_montantht",
                    "vdl_tauxtvacode",
                    "transactioncurrencyid",
                    "vdl_zonegeographiquecode"
                ),
                TopCount = 1
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition("vdl_isactif", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_produitid", ConditionOperator.Equal, produitRef.Id);

            if (relation != null)
                query.Criteria.AddCondition("vdl_relationcode", ConditionOperator.Equal, relation.Value);

            if (natureRelation != null)
                query.Criteria.AddCondition("vdl_naturerelationcode", ConditionOperator.Equal, natureRelation.Value);

            if (deviseRef != null)
                query.Criteria.AddCondition("transactioncurrencyid", ConditionOperator.Equal, deviseRef.Id);

            AddDateValidityConditions(query);

            var result = service.RetrieveMultiple(query);

            if (result.Entities.Count > 0)
                return result.Entities[0];

            return GetListePrixReference(service, produitRef, deviseRef);
        }

        private Entity GetListePrixReference(
            IOrganizationService service,
            EntityReference produitRef,
            EntityReference deviseRef)
        {
            var query = new QueryExpression("vdl_listeprix")
            {
                ColumnSet = new ColumnSet(
                    "vdl_listeprixid",
                    "vdl_nom",
                    "vdl_montantht",
                    "vdl_tauxtvacode",
                    "transactioncurrencyid",
                    "vdl_zonegeographiquecode"
                ),
                TopCount = 1
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition("vdl_isactif", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_isprixreference", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_produitid", ConditionOperator.Equal, produitRef.Id);

            if (deviseRef != null)
                query.Criteria.AddCondition("transactioncurrencyid", ConditionOperator.Equal, deviseRef.Id);

            AddDateValidityConditions(query);

            var result = service.RetrieveMultiple(query);

            if (result.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    "Aucune liste de prix active ou prix de référence n'a été trouvée pour ce produit."
                );
            }

            return result.Entities[0];
        }

        private void AddDateValidityConditions(QueryExpression query)
        {
            var today = DateTime.UtcNow.Date;

            var validityFilter = new FilterExpression(LogicalOperator.And);

            var startFilter = new FilterExpression(LogicalOperator.Or);
            startFilter.AddCondition("vdl_datedebutvalidite", ConditionOperator.Null);
            startFilter.AddCondition("vdl_datedebutvalidite", ConditionOperator.OnOrBefore, today);

            var endFilter = new FilterExpression(LogicalOperator.Or);
            endFilter.AddCondition("vdl_datefinvalidite", ConditionOperator.Null);
            endFilter.AddCondition("vdl_datefinvalidite", ConditionOperator.OnOrAfter, today);

            validityFilter.AddFilter(startFilter);
            validityFilter.AddFilter(endFilter);

            query.Criteria.AddFilter(validityFilter);
        }

        private void CalculerMontants(Entity target, Entity preImage)
        {
            decimal prixUnitaireHT =
                GetMoneyValue(target, preImage, "vdl_prixunitaireht");

            decimal quantite =
                GetDecimalValue(target, preImage, "vdl_quantite");

            if (quantite <= 0)
            {
                quantite = 1m;
                target["vdl_quantite"] = quantite;
            }

            bool remiseEnPourcentage =
                GetBooleanValue(target, preImage, "vdl_istyperemise");

            decimal remisePourcentage =
                GetDecimalValue(target, preImage, "vdl_remise");

            decimal remiseValeur =
                GetDecimalValue(target, preImage, "vdl_remisevaleur");

            decimal montantBrutHT = prixUnitaireHT * quantite;
            decimal montantRemise = 0m;

            if (remiseEnPourcentage)
            {
                montantRemise = montantBrutHT * remisePourcentage / 100m;
                target["vdl_remisevaleur"] = Math.Round(montantRemise, 2);
            }
            else
            {
                montantRemise = remiseValeur;

                if (montantBrutHT > 0)
                {
                    target["vdl_remise"] =
                        Math.Round(montantRemise / montantBrutHT * 100m, 2);
                }
            }

            decimal montantHT = montantBrutHT - montantRemise;

            if (montantHT < 0)
                montantHT = 0m;

            decimal tauxTva = GetTauxTva(target, preImage);

            decimal montantTVA = montantHT * tauxTva / 100m;
            decimal montantTTC = montantHT + montantTVA;

            target["vdl_montantht"] = new Money(Math.Round(montantHT, 2));
            target["vdl_montanttva"] = new Money(Math.Round(montantTVA, 2));
            target["vdl_montantttc"] = new Money(Math.Round(montantTTC, 2));
        }

        private decimal GetTauxTva(Entity target, Entity preImage)
        {
            var option =
                GetOptionSetValue(target, preImage, "vdl_tauxtvacode");

            if (option == null)
                return 0m;

            switch (option.Value)
            {
                // À adapter selon les vraies valeurs de ton optionset TVA.
                case 948300000:
                    return 0m;

                case 948300001:
                    return 5.5m;

                case 948300002:
                    return 10m;

                case 948300003:
                    return 20m;

                default:
                    return 0m;
            }
        }

        private Money GetMoney(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<Money>(fieldName);

            return preImage?.GetAttributeValue<Money>(fieldName);
        }

        private decimal GetMoneyValue(Entity target, Entity preImage, string fieldName)
        {
            return GetMoney(target, preImage, fieldName)?.Value ?? 0m;
        }

        private decimal GetDecimalValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<decimal>(fieldName);

            return preImage?.GetAttributeValue<decimal>(fieldName) ?? 0m;
        }

        private bool GetBooleanValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<bool>(fieldName);

            return preImage?.GetAttributeValue<bool>(fieldName) ?? false;
        }

        private OptionSetValue GetOptionSetValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<OptionSetValue>(fieldName);

            return preImage?.GetAttributeValue<OptionSetValue>(fieldName);
        }
        private void GenererNomProduitOpportunite(
        IOrganizationService service,
        Entity target,
        EntityReference produitRef,
        Entity listePrix)
        {
            string nomActuel = target.GetAttributeValue<string>("vdl_nom");

            if (!string.IsNullOrWhiteSpace(nomActuel))
                return;

            Entity produit = service.Retrieve(
                produitRef.LogicalName,
                produitRef.Id,
                new ColumnSet("vdl_nom")
            );

            string nomProduit = produit.GetAttributeValue<string>("vdl_nom");
            string nomTarification = listePrix.GetAttributeValue<string>("vdl_nom");

            string zone = null;

            if (listePrix.FormattedValues.Contains("vdl_zonegeographiquecode"))
            {
                zone = listePrix.FormattedValues["vdl_zonegeographiquecode"];
            }

            if (!string.IsNullOrWhiteSpace(zone))
            {
                target["vdl_nom"] = $"{nomProduit} - {nomTarification} - {zone}";
            }
            else
            {
                target["vdl_nom"] = $"{nomProduit} - {nomTarification}";
            }
        }

        private void CalculTotauxOpportunite(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            Entity produitOpportunite = null;

            if (context.PostEntityImages.Contains("Image"))
            {
                produitOpportunite = context.PostEntityImages["Image"];
            }
            else if (context.PreEntityImages.Contains("Image"))
            {
                produitOpportunite = context.PreEntityImages["Image"];
            }
            else if (context.InputParameters.Contains("Target") &&
                     context.InputParameters["Target"] is Entity target)
            {
                produitOpportunite = target;
            }

            if (produitOpportunite == null)
                return;

            var opportuniteRef =
                produitOpportunite.GetAttributeValue<EntityReference>("vdl_opportuniteid");

            if (opportuniteRef == null)
                return;

            var query = new QueryExpression(EntityNames.ProduitOpportunite)
            {
                ColumnSet = new ColumnSet(
                    "vdl_montantht",
                    "vdl_montanttva",
                    "vdl_montantttc"
                )
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition("vdl_opportuniteid", ConditionOperator.Equal, opportuniteRef.Id);

            var produits = service.RetrieveMultiple(query);

            decimal totalHT = 0m;
            decimal totalTVA = 0m;
            decimal totalTTC = 0m;

            foreach (var produit in produits.Entities)
            {
                totalHT += produit.GetAttributeValue<Money>("vdl_montantht")?.Value ?? 0m;
                totalTVA += produit.GetAttributeValue<Money>("vdl_montanttva")?.Value ?? 0m;
                totalTTC += produit.GetAttributeValue<Money>("vdl_montantttc")?.Value ?? 0m;
            }

            var updateOpportunite = new Entity(EntityNames.Opportunite, opportuniteRef.Id);
            updateOpportunite["vdl_montantht"] = new Money(Math.Round(totalHT, 2));
            updateOpportunite["vdl_montanttva"] = new Money(Math.Round(totalTVA, 2));
            updateOpportunite["vdl_montantttc"] = new Money(Math.Round(totalTTC, 2));

            service.Update(updateOpportunite);
        }
    }
}