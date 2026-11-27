using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vindilog.Plugins.Common.Calcul
{
    public static class CalculRemise
    {
        public static (
            decimal Pourcentage,
            decimal Valeur
        ) Calculer(
            decimal montantHTAvantRemise,
            bool isRemiseEnPourcentage,
            decimal remiseSaisie)
        {
            if (montantHTAvantRemise < 0m)
                throw new ArgumentException(
                    "Le montant HT ne peut pas être négatif.");

            if (remiseSaisie < 0m)
                throw new ArgumentException(
                    "La remise ne peut pas être négative.");

            decimal pourcentage;
            decimal valeur;

            if (isRemiseEnPourcentage)
            {
                if (remiseSaisie > 100m)
                    throw new ArgumentException(
                        "Le pourcentage ne peut pas dépasser 100.");

                pourcentage = remiseSaisie;

                valeur = Math.Round(
                    montantHTAvantRemise * pourcentage / 100m,
                    2,
                    MidpointRounding.AwayFromZero);
            }
            else
            {
                if (remiseSaisie > montantHTAvantRemise)
                    throw new ArgumentException(
                        "La remise dépasse le montant HT.");

                valeur = remiseSaisie;

                pourcentage = montantHTAvantRemise == 0m
                    ? 0m
                    : Math.Round(
                        valeur / montantHTAvantRemise * 100m,
                        2,
                        MidpointRounding.AwayFromZero);
            }

            return (pourcentage, valeur);
        }
    }
}
