using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vindilog.Plugins
{
    public static class Commun
    {
        /// <summary>
        /// Calcul le montant total pour les produits de x.
        /// Ajoute la famille de produit sur le produit de x
        /// </summary>
        public static void CalculLigne(IOrganizationService _organizationService, Entity _entite, Entity _entiteParent)
        {
            EntityReference taxeRef = _entite.GetAttributeValue<EntityReference>("vdl_codetaxeid");

            Decimal montantTaxe = taxeRef == null ? 0 : _organizationService.Retrieve(taxeRef.LogicalName, taxeRef.Id, new ColumnSet("vdl_montantpourcentage")).GetAttributeValue<Decimal>("vdl_montantpourcentage");

            //Regarde si le client est taxable
            EntityReference client = _entiteParent.GetAttributeValue<EntityReference>("vdl_clientid");
            Entity Client = _organizationService.Retrieve(client.LogicalName, client.Id, new ColumnSet("vdl_istaxable"));

            if (!Client.GetAttributeValue<Boolean>("vdl_istaxable"))
            {
                montantTaxe = 0;
            }

            Boolean remiseMontant = _entite.GetAttributeValue<Boolean>("vdl_isremise");

            Money prixUnitaire = _entite.GetAttributeValue<Money>("vdl_prixunitaire");
            Decimal prixUnitaireVal = prixUnitaire != null ? prixUnitaire.Value : 0;

            var quantité = _entite.GetAttributeValue<Decimal>("vdl_quantite");

            Money remise = _entite.GetAttributeValue<Money>("vdl_remise");
            Decimal remiseVal = remise != null ? remise.Value : 0;

            Decimal remisePourcentage = _entite.GetAttributeValue<Decimal>("vdl_remisepourcentage") / 100;

            Decimal total = 0;
            Entity entite = new Entity(_entite.LogicalName, _entite.Id);
            // entite["vdl_name"] = _entite.GetAttributeValue<String>("vdl_name");

            if (prixUnitaireVal == 0)
            {
                total = 0;
                remisePourcentage = 0;
                remise = new Money(0);
                montantTaxe = 0;
            }
            else
            {
                if (quantité == 0)
                {
                    total = 0;
                    remisePourcentage = 0;
                    remiseVal = 0;
                }
                else if (remiseMontant)
                {
                    //  total = (quantité * Math.Round(prixUnitaireVal - remiseVal)) * (1 + montantTaxe / 100);

                    remisePourcentage = remiseVal / prixUnitaireVal / quantité;

                    entite.Attributes.Add("vdl_remisepourcentage", remisePourcentage * 100);
                    entite.Attributes.Add("vdl_remise", new Money(remiseVal));
                }
                else
                {
                    //total = quantité * Math.Round(prixUnitaireVal * (1 - remisePourcentage) * (1 + montantTaxe / 100), 2);

                    remiseVal = remisePourcentage * prixUnitaireVal * quantité;
                    Money mRemise = new Money(remiseVal);
                    entite.Attributes.Add("vdl_remise", mRemise);
                    entite.Attributes.Add("vdl_remisepourcentage", remisePourcentage * 100);
                }
            }

            Money mMontantHT = new Money(prixUnitaireVal * quantité - remiseVal);
            Money mTaxes = new Money(mMontantHT.Value * montantTaxe / 100);
            Money mTotal = new Money(mMontantHT.Value + mTaxes.Value);

            // --- CORRECTION COEFF ---
            // Utiliser d'abord le coeff DE LA LIGNE (historisé). S'il n'existe pas encore,
            // on le "snapshot" depuis le contrat UNE SEULE FOIS, puis on calcule avec celui de la ligne.
            Decimal coeffLigne = 1;

            if (_entite.Contains("vdl_coefficientactif"))
            {
                coeffLigne = _entite.GetAttributeValue<Decimal>("vdl_coefficientactif");
            }
            else if (_entiteParent.Contains("vdl_coefficientactif"))
            {
                coeffLigne = _entiteParent.GetAttributeValue<Decimal>("vdl_coefficientactif");
                entite.Attributes.Add("vdl_coefficientactif", coeffLigne); // snapshot une fois
            }

            mMontantHT = new Money(Math.Round(coeffLigne * mMontantHT.Value, 2));
            mTaxes.Value = Math.Round(mMontantHT.Value * montantTaxe / 100, 2);
            mTotal.Value = Math.Round(mMontantHT.Value + mTaxes.Value, 2);
            // --- FIN CORRECTION COEFF ---

            entite.Attributes.Add("vdl_taxes", mTaxes);
            entite.Attributes.Add("vdl_total", mTotal);
            entite.Attributes.Add("vdl_montantht", mMontantHT);

            //Ajoute le produit parent
            EntityReference produitRef = _entite.GetAttributeValue<EntityReference>("vdl_produitid");
            if (produitRef != null)
            {
                EntityReference produitParentRef = _organizationService.Retrieve(produitRef.LogicalName, produitRef.Id, new ColumnSet("vdl_familleid")).GetAttributeValue<EntityReference>("vdl_familleid");

                entite.Attributes.Add("vdl_produitparentid", produitParentRef);
            }

            //throw new InvalidPluginExecutionException($"Taxes : {mTaxes.Value}");

            _organizationService.Update(entite);
        }
        

        /// <summary>
        /// Calcul le montant HT des produits de devis/commande/facture/opportunité
        /// </summary>
        /// <param name="_organizationService"></param>
        /// <param name="_entite"></param>
        /// <param name="_entiteParent"></param>
        public static void CalculMontantGlobal(IOrganizationService _organizationService, Entity _entite, Entity _entiteParent, ITracingService tracing)
        {
            if (_entiteParent == null) return;

            // Construction des filtres : parent et actif
            FilterExpression filter = new FilterExpression(LogicalOperator.And);
            filter.AddCondition(new ConditionExpression(_entiteParent.LogicalName + "id", ConditionOperator.Equal, _entiteParent.Id));
            filter.AddCondition(new ConditionExpression("statecode", ConditionOperator.Equal, 0));

            QueryExpression query = new QueryExpression(_entite.LogicalName)
            {
                ColumnSet = new ColumnSet("vdl_prixunitaire", "vdl_taxes", "vdl_quantite", "vdl_remise", "vdl_montantht"),
                Criteria = { Filters = { filter } }
            };

            var entiteCol = _organizationService.RetrieveMultiple(query);

            Decimal montantHT = 0;
            Decimal taxes = 0;

            foreach (var entite in entiteCol.Entities)
            {
                taxes += entite.GetAttributeValue<Money>("vdl_taxes")?.Value ?? 0;
                montantHT += entite.GetAttributeValue<Money>("vdl_montantht")?.Value ?? 0;
            }

            _entiteParent["vdl_montantht"] = new Money(montantHT);
            _entiteParent["vdl_taxes"] = new Money(taxes);
            _entiteParent["vdl_montantttc"] = new Money(montantHT + taxes);

            _organizationService.Update(_entiteParent);
        }

        /// <summary>
        /// Calcul le montant total des produits de devis/commande/facture/opportunité
        /// </summary>
        /// <param name="_organizationService"></param>
        /// <param name="_entite"></param>
        public static void CalculMontantTTC(IOrganizationService _organizationService, Entity _entite)
        {
            Boolean isRemise = _entite.GetAttributeValue<Boolean>("vdl_isremise");

            Money montantInitial = _entite.GetAttributeValue<Money>("vdl_montantht");
            Decimal montantInitialVal = montantInitial != null ? montantInitial.Value : 0;

            Money remise = _entite.GetAttributeValue<Money>("vdl_remise");

            Decimal remiseVal = remise != null ? remise.Value : 0;
            if (remiseVal == 0)
            {
                remise = new Money(0);
            }

            Decimal remisePourcentage = _entite.GetAttributeValue<Decimal>("vdl_remisepourcentage");

            Money mTaxes = _entite.GetAttributeValue<Money>("vdl_taxes");
            Decimal taxesVal = mTaxes != null ? mTaxes.Value : 0;
            mTaxes = new Money(taxesVal);

            Decimal total = 0;

            Entity entite = new Entity(_entite.LogicalName, _entite.Id);

            if (montantInitialVal == 0)
            {
                total = 0;
                remisePourcentage = 0;
                remise = new Money(0);
                mTaxes = new Money(0);
            }
            else
            {
                if (isRemise)
                {
                    remisePourcentage = 100 * remiseVal / (montantInitialVal + taxesVal);
                    total = montantInitialVal - remiseVal + taxesVal;
                }
                else
                {
                    remiseVal = remisePourcentage * (montantInitialVal + taxesVal) / 100;
                    remise.Value = remiseVal;

                    total = (montantInitialVal + taxesVal) * (1 - remisePourcentage / 100);
                }
            }

            Money mTotal = new Money(total);

            entite.Attributes.Add("vdl_taxes", mTaxes);
            entite.Attributes.Add("vdl_montantttc", mTotal);

            _organizationService.Update(entite);
        }


    }
}