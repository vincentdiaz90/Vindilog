using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vindilog.Plugins.Common
{
    public static class InitialisationProduit
    {
        public static void Appliquer(
            IOrganizationService service,
            Entity target,
            EntityReference produitRef,
            IDictionary<string, string> correspondances)
        {
            if (service == null || target == null ||
                produitRef == null || correspondances == null)
            {
                throw new InvalidPluginExecutionException(
                    "Paramètres d'initialisation du produit invalides.");
            }

            if (produitRef.LogicalName != EntityNames.Produit)
            {
                throw new InvalidPluginExecutionException(
                    "La référence sélectionnée n'est pas un produit.");
            }

            if (correspondances.Count == 0)
                return;

            // Lire uniquement les champs nécessaires.
            var colonnes = new List<string>(
                correspondances.Keys);

            Entity produit = service.Retrieve(
                produitRef.LogicalName,
                produitRef.Id,
                new ColumnSet(colonnes.ToArray()));

            // Copier les valeurs du produit dans la ligne.
            foreach (var correspondance in correspondances)
            {
                string champSource = correspondance.Key;
                string champDestination = correspondance.Value;

                if (!produit.Contains(champSource) ||
                    produit[champSource] == null)
                {
                    throw new InvalidPluginExecutionException(
                        $"Le champ produit {champSource} est absent.");
                }

                object valeur = produit[champSource];

                if (valeur is Money montant)
                {
                    target[champDestination] =
                        new Money(montant.Value);
                }
                else
                {
                    target[champDestination] = valeur;
                }
            }
        }
    }
}