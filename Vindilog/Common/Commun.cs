using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Vindilog.Plugins
{
    public static class Commun
    {
        public static Entity GetTarget(IPluginExecutionContext context)
        {
            if (!context.InputParameters.Contains("Target"))
                return null;

            return context.InputParameters["Target"] as Entity;
        }

        public static Entity GetPreImage(IPluginExecutionContext context, string imageName = "Image")
        {
            if (context.PreEntityImages != null &&
                context.PreEntityImages.Contains(imageName))
            {
                return context.PreEntityImages[imageName];
            }

            return null;
        }

        public static Entity GetPostImage(IPluginExecutionContext context, string imageName = "Image")
        {
            if (context.PostEntityImages != null &&
                context.PostEntityImages.Contains(imageName))
            {
                return context.PostEntityImages[imageName];
            }

            return null;
        }

        public static Entity GetImageOrTarget(IPluginExecutionContext context)
        {
            Entity postImage = GetPostImage(context);
            if (postImage != null)
                return postImage;

            Entity preImage = GetPreImage(context);
            if (preImage != null)
                return preImage;

            return GetTarget(context);
        }

        public static Entity GetListePrix(
            IOrganizationService service,
            EntityReference produitRef,
            Entity parent)
        {
            OptionSetValue relation =
                parent.GetAttributeValue<OptionSetValue>("vdl_relationcode");

            OptionSetValue natureRelation =
                parent.GetAttributeValue<OptionSetValue>("vdl_naturerelationcode");

            EntityReference deviseRef =
                parent.GetAttributeValue<EntityReference>("transactioncurrencyid");

            QueryExpression query = new QueryExpression("vdl_listeprix")
            {
                ColumnSet = GetListePrixColumnSet(),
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

            EntityCollection result = service.RetrieveMultiple(query);

            if (result.Entities.Count > 0)
                return result.Entities[0];

            return GetListePrixReference(service, produitRef, deviseRef);
        }

        private static Entity GetListePrixReference(
            IOrganizationService service,
            EntityReference produitRef,
            EntityReference deviseRef)
        {
            QueryExpression query = new QueryExpression("vdl_listeprix")
            {
                ColumnSet = GetListePrixColumnSet(),
                TopCount = 1
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition("vdl_isactif", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_isprixreference", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_produitid", ConditionOperator.Equal, produitRef.Id);

            if (deviseRef != null)
                query.Criteria.AddCondition("transactioncurrencyid", ConditionOperator.Equal, deviseRef.Id);

            AddDateValidityConditions(query);

            EntityCollection result = service.RetrieveMultiple(query);

            if (result.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    "Aucune liste de prix active ou prix de référence n'a été trouvée pour ce produit."
                );
            }

            return result.Entities[0];
        }

        private static ColumnSet GetListePrixColumnSet()
        {
            return new ColumnSet(
                "vdl_listeprixid",
                "vdl_nom",
                "vdl_montantht",
                "vdl_tauxtvacode",
                "transactioncurrencyid",
                "vdl_zonegeographiquecode"
            );
        }

        private static void AddDateValidityConditions(QueryExpression query)
        {
            DateTime today = DateTime.UtcNow.Date;

            FilterExpression validityFilter = new FilterExpression(LogicalOperator.And);

            FilterExpression startFilter = new FilterExpression(LogicalOperator.Or);
            startFilter.AddCondition("vdl_datedebutvalidite", ConditionOperator.Null);
            startFilter.AddCondition("vdl_datedebutvalidite", ConditionOperator.OnOrBefore, today);

            FilterExpression endFilter = new FilterExpression(LogicalOperator.Or);
            endFilter.AddCondition("vdl_datefinvalidite", ConditionOperator.Null);
            endFilter.AddCondition("vdl_datefinvalidite", ConditionOperator.OnOrAfter, today);

            validityFilter.AddFilter(startFilter);
            validityFilter.AddFilter(endFilter);

            query.Criteria.AddFilter(validityFilter);
        }

        public static void AppliquerListePrix(Entity target, Entity listePrix)
        {
            target["vdl_tarificationid"] = listePrix.ToEntityReference();

            EntityReference deviseRef =
                listePrix.GetAttributeValue<EntityReference>("transactioncurrencyid");

            if (deviseRef != null)
                target["transactioncurrencyid"] = deviseRef;

            Decimal prixUnitaire =
                listePrix.GetAttributeValue<Money>("vdl_montantht")?.Value ?? 0m;

            target["vdl_prixunitaireht"] = new Money(prixUnitaire);

            OptionSetValue tauxTva =
                listePrix.GetAttributeValue<OptionSetValue>("vdl_tauxtvacode");

            if (tauxTva != null)
                target["vdl_tauxtvacode"] = tauxTva;
        }

        public static void GenererNomProduit(
            IOrganizationService service,
            Entity target,
            EntityReference produitRef,
            Entity listePrix)
        {
            String nomActuel = target.GetAttributeValue<String>("vdl_nom");

            if (!String.IsNullOrWhiteSpace(nomActuel))
                return;

            Entity produit = service.Retrieve(
                produitRef.LogicalName,
                produitRef.Id,
                new ColumnSet("vdl_nom")
            );

            String nomProduit = produit.GetAttributeValue<String>("vdl_nom");
            String nomTarification = listePrix.GetAttributeValue<String>("vdl_nom");

            String zone = null;

            if (listePrix.FormattedValues.Contains("vdl_zonegeographiquecode"))
            {
                zone = listePrix.FormattedValues["vdl_zonegeographiquecode"];
            }

            if (!string.IsNullOrWhiteSpace(zone))
                target["vdl_nom"] = $"{nomProduit} - {nomTarification} - {zone}";
            else
                target["vdl_nom"] = $"{nomProduit} - {nomTarification}";
        }

        public static void CalculerMontantsLigne(
            Entity target,
            Entity preImage,
            Boolean avecRemise)
        {
            Decimal prixUnitaireHT =
                GetMoneyValue(target, preImage, "vdl_prixunitaireht");

            Decimal quantite =
                GetDecimalValue(target, preImage, "vdl_quantite");

            if (quantite <= 0)
            {
                quantite = 1m;
                target["vdl_quantite"] = quantite;
            }

            Decimal montantBrutHT = prixUnitaireHT * quantite;
            Decimal montantRemise = 0m;

            if (avecRemise)
            {
                montantRemise = CalculerRemise(target, preImage, montantBrutHT);
            }

            Decimal montantHT = montantBrutHT - montantRemise;

            if (montantHT < 0)
                montantHT = 0m;

            Decimal tauxTva = GetTauxTva(target, preImage);

            Decimal montantTVA = montantHT * tauxTva / 100m;
            Decimal montantTTC = montantHT + montantTVA;

            target["vdl_montantht"] = new Money(Math.Round(montantHT, 2));
            target["vdl_montanttva"] = new Money(Math.Round(montantTVA, 2));
            target["vdl_montantttc"] = new Money(Math.Round(montantTTC, 2));
        }

        private static Decimal CalculerRemise(
            Entity target,
            Entity preImage,
            Decimal montantBrutHT)
        {
            Boolean remiseEnPourcentage =
                GetBooleanValue(target, preImage, "vdl_istyperemise");

            Decimal remisePourcentage =
                GetDecimalValue(target, preImage, "vdl_remise");

            Decimal remiseValeur =
                GetDecimalValue(target, preImage, "vdl_remisevaleur");

            if (remiseEnPourcentage)
            {
                Decimal montantRemise = montantBrutHT * remisePourcentage / 100m;
                target["vdl_remisevaleur"] = Math.Round(montantRemise, 2);
                return montantRemise;
            }
            else
            {
                if (montantBrutHT > 0)
                {
                    target["vdl_remise"] =
                        Math.Round(remiseValeur / montantBrutHT * 100m, 2);
                }

                return remiseValeur;
            }
        }

        private static Decimal GetTauxTva(Entity target, Entity preImage)
        {
            OptionSetValue option =
                GetOptionSetValue(target, preImage, "vdl_tauxtvacode");

            if (option == null)
                return 0m;

            switch (option.Value)
            {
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

        public static void CalculerTotauxParent(
            IOrganizationService service,
            IPluginExecutionContext context,
            String parentLogicalName,
            String childLogicalName,
            String parentLookupName)
        {
            Entity child = GetImageOrTarget(context);

            if (child == null)
                return;

            EntityReference parentRef =
                child.GetAttributeValue<EntityReference>(parentLookupName);

            if (parentRef == null)
                return;

            QueryExpression query = new QueryExpression(childLogicalName)
            {
                ColumnSet = new ColumnSet(
                    "vdl_montantht",
                    "vdl_montanttva",
                    "vdl_montantttc"
                )
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition(parentLookupName, ConditionOperator.Equal, parentRef.Id);

            EntityCollection children = service.RetrieveMultiple(query);

            Decimal totalHT = 0m;
            Decimal totalTVA = 0m;
            Decimal totalTTC = 0m;

            foreach (Entity line in children.Entities)
            {
                totalHT += line.GetAttributeValue<Money>("vdl_montantht")?.Value ?? 0m;
                totalTVA += line.GetAttributeValue<Money>("vdl_montanttva")?.Value ?? 0m;
                totalTTC += line.GetAttributeValue<Money>("vdl_montantttc")?.Value ?? 0m;
            }

            Entity updateParent = new Entity(parentLogicalName, parentRef.Id);
            updateParent["vdl_montantht"] = new Money(Math.Round(totalHT, 2));
            updateParent["vdl_montanttva"] = new Money(Math.Round(totalTVA, 2));
            updateParent["vdl_montantttc"] = new Money(Math.Round(totalTTC, 2));

            service.Update(updateParent);
        }

        private static Money GetMoney(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<Money>(fieldName);

            return preImage?.GetAttributeValue<Money>(fieldName);
        }

        private static Decimal GetMoneyValue(Entity target, Entity preImage, string fieldName)
        {
            return GetMoney(target, preImage, fieldName)?.Value ?? 0m;
        }

        private static Decimal GetDecimalValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<decimal>(fieldName);

            return preImage?.GetAttributeValue<decimal>(fieldName) ?? 0m;
        }

        private static Boolean GetBooleanValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<bool>(fieldName);

            return preImage?.GetAttributeValue<bool>(fieldName) ?? false;
        }

        private static OptionSetValue GetOptionSetValue(Entity target, Entity preImage, string fieldName)
        {
            if (target.Contains(fieldName))
                return target.GetAttributeValue<OptionSetValue>(fieldName);

            return preImage?.GetAttributeValue<OptionSetValue>(fieldName);
        }
    }
}