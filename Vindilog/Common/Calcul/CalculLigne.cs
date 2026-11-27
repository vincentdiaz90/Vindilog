
using System;

namespace Vindilog.Plugins.Common.Calcul
{
    public static class CalculLigne
    {
        // Calculs du coût et du prix catalogue.
        public static (
            decimal CoutRevientTotal,
            decimal PrixCatalogueTotalHT
        ) CalculerTotauxBase(
            decimal quantite,
            decimal coutRevientUnitaire,
            decimal prixCatalogueHTUnitaire)
        {
            if (quantite <= 0m)
                throw new ArgumentException(
                    "La quantité doit être supérieure à zéro.");

            if (coutRevientUnitaire < 0m)
                throw new ArgumentException(
                    "Le coût de revient ne peut pas être négatif.");

            if (prixCatalogueHTUnitaire < 0m)
                throw new ArgumentException(
                    "Le prix catalogue ne peut pas être négatif.");

            decimal coutTotal = Math.Round(
                coutRevientUnitaire * quantite,
                2,
                MidpointRounding.AwayFromZero);

            decimal prixTotal = Math.Round(
                prixCatalogueHTUnitaire * quantite,
                2,
                MidpointRounding.AwayFromZero);

            return (coutTotal, prixTotal);
        }

        // Calculs du prix réellement appliqué après remise.
        public static (
            decimal PrixAppliqueHTUnitaire,
            decimal TotalAppliqueHT
        ) CalculerPrixApplique(
            decimal quantite,
            decimal prixCatalogueTotalHT,
            decimal remiseValeur)
        {
            if (quantite <= 0m)
                throw new ArgumentException(
                    "La quantité doit être supérieure à zéro.");

            if (prixCatalogueTotalHT < 0m)
                throw new ArgumentException(
                    "Le prix catalogue ne peut pas être négatif.");

            if (remiseValeur < 0m ||
                remiseValeur > prixCatalogueTotalHT)
                throw new ArgumentException(
                    "La remise est invalide.");

            decimal totalAppliqueHT = Math.Round(
                prixCatalogueTotalHT - remiseValeur,
                2,
                MidpointRounding.AwayFromZero);

            decimal prixAppliqueUnitaire = Math.Round(
                totalAppliqueHT / quantite,
                2,
                MidpointRounding.AwayFromZero);

            return (
                prixAppliqueUnitaire,
                totalAppliqueHT
            );
        }


        public static (
            decimal MargeHTUnitaire,
            decimal MargeHT
        ) CalculerMarges(
            decimal prixAppliqueHTUnitaire,
            decimal coutRevientUnitaire,
            decimal totalAppliqueHT,
            decimal coutRevientTotal)
        {
            decimal margeUnitaire = Math.Round(
                prixAppliqueHTUnitaire - coutRevientUnitaire,
                2,
                MidpointRounding.AwayFromZero
            );

            decimal margeTotale = Math.Round(
                totalAppliqueHT - coutRevientTotal,
                2,
                MidpointRounding.AwayFromZero
            );

            return (
                margeUnitaire,
                margeTotale
            );
        }


        public static (
            decimal Taxe,
            decimal PrixTTC
        ) CalculerTaxe(
            decimal montantHT,
            decimal tauxTaxe)
        {
            if (montantHT < 0m)
            {
                throw new ArgumentException(
                    "Le montant HT ne peut pas être négatif."
                );
            }

            if (tauxTaxe < 0m)
            {
                throw new ArgumentException(
                    "Le taux de taxe ne peut pas être négatif."
                );
            }

            decimal taxe = Math.Round(
                montantHT * tauxTaxe / 100m,
                2,
                MidpointRounding.AwayFromZero
            );

            decimal prixTTC = Math.Round(
                montantHT + taxe,
                2,
                MidpointRounding.AwayFromZero
            );

            return (taxe, prixTTC);
        }

    }
}
