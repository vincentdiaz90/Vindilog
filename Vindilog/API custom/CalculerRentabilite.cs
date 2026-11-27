
using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Vindilog.Plugins
{
    public class CalculerRentabilite : IPlugin
    {
        public void Execute(IServiceProvider serviceProvider)
        {
            var context = (IPluginExecutionContext)
                serviceProvider.GetService(
                    typeof(IPluginExecutionContext));

            var factory = (IOrganizationServiceFactory)
                serviceProvider.GetService(
                    typeof(IOrganizationServiceFactory));

            var service = factory.CreateOrganizationService(
                context.UserId);

            // 1. Vérifier le paramètre d'entrée
            if (!context.InputParameters.Contains("DevisId") ||
                !(context.InputParameters["DevisId"] is Guid devisId) ||
                devisId == Guid.Empty)
            {
                throw new InvalidPluginExecutionException(
                    "Le paramètre DevisId est invalide.");
            }

            // 2. Récupérer les données du devis
            var devis = service.Retrieve(
                "vdl_devis",
                devisId,
                new ColumnSet(
                    "vdl_prixvente",
                    "vdl_coutrevient")
            );

            var prixVente = devis
                .GetAttributeValue<Money>("vdl_prixvente")?.Value;

            var coutRevient = devis
                .GetAttributeValue<Money>("vdl_coutrevient")?.Value;

            if (!prixVente.HasValue || !coutRevient.HasValue)
            {
                throw new InvalidPluginExecutionException(
                    "Le prix de vente et le coût de revient sont obligatoires.");
            }

            if (prixVente.Value <= 0)
            {
                throw new InvalidPluginExecutionException(
                    "Le prix de vente doit être supérieur à zéro.");
            }

            // 3. Calculer les résultats
            decimal marge = prixVente.Value - coutRevient.Value;

            decimal tauxRentabilite = Math.Round(
                (marge / prixVente.Value) * 100m,
                2
            );

            // 4. Mettre à jour uniquement les champs calculés
            var devisUpdate = new Entity("vdl_devis", devisId);

            devisUpdate["vdl_marge"] = new Money(marge);
            devisUpdate["vdl_tauxrentabilite"] = tauxRentabilite;

            service.Update(devisUpdate);

            // 5. Retourner les résultats à la Custom API
            context.OutputParameters["Marge"] = marge;
            context.OutputParameters["TauxRentabilite"] =
                tauxRentabilite;
        }
    }
}
