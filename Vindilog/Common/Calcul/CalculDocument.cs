using System;
using System.Collections.Generic;
using System.Linq;

namespace Vindilog.Plugins.Common.Calcul
{
    public sealed class LigneDocument
    {
        public decimal? HT { get; }
        public decimal? Cout { get; }
        public decimal? TauxTaxe { get; }
        public decimal? Taxe { get; }
        public LigneDocument(decimal? ht, decimal? cout, decimal? tauxTaxe, decimal? taxe)
        { HT = ht; Cout = cout; TauxTaxe = tauxTaxe; Taxe = taxe; }
    }

    public sealed class TotauxDocument
    {
        public decimal? HTAvantRemise { get; internal set; }
        public decimal? Cout { get; internal set; }
        public decimal? RemiseValeur { get; internal set; }
        public decimal? RemisePourcentage { get; internal set; }
        public decimal? HTNet { get; internal set; }
        public decimal? Taxe { get; internal set; }
        public decimal? TTC { get; internal set; }
        public decimal? Marge => HTNet - Cout;
        public decimal? TauxMarge => Cout > 0m && Marge.HasValue
            ? CalculDocument.Arrondir(Marge.Value / Cout.Value * 100m) : (decimal?)null;
        public decimal? TauxMarque => HTNet > 0m && Marge.HasValue
            ? CalculDocument.Arrondir(Marge.Value / HTNet.Value * 100m) : (decimal?)null;
    }

    public static class CalculDocument
    {
        public static decimal Arrondir(decimal valeur) => Math.Round(valeur, 2, MidpointRounding.AwayFromZero);

        public static TotauxDocument Calculer(IEnumerable<LigneDocument> lignes,
            bool remiseEnPourcentage, decimal? remiseSaisie)
        {
            if (lignes == null) throw new ArgumentNullException(nameof(lignes));
            var liste = lignes.ToList();
            decimal saisie = remiseSaisie ?? 0m;
            if (saisie < 0m || (remiseEnPourcentage && saisie > 100m))
                throw new ArgumentException("La remise doit être positive et son pourcentage ne peut pas dépasser 100.");
            if (liste.Any(l => l == null || l.HT < 0m || l.Cout < 0m || l.TauxTaxe < 0m || l.Taxe < 0m))
                throw new ArgumentException("Une ligne contient des montants invalides.");
            var resultat = new TotauxDocument
            {
                HTAvantRemise = liste.All(l => l.HT.HasValue) ? liste.Sum(l => l.HT.Value) : (decimal?)null,
                Cout = liste.All(l => l.Cout.HasValue) ? liste.Sum(l => l.Cout.Value) : (decimal?)null
            };
            // Ne pas présenter un total partiel comme définitif si une ligne est incomplète.
            if (!resultat.HTAvantRemise.HasValue) return resultat;
            decimal ht = resultat.HTAvantRemise.Value;
            // Sur un document vide, préserver la saisie mais remettre les montants à zéro.
            var remise = CalculRemise.Calculer(ht, remiseEnPourcentage, liste.Count == 0 ? 0m : saisie);
            resultat.RemiseValeur = Arrondir(remise.Valeur);
            resultat.RemisePourcentage = remise.Pourcentage;
            resultat.HTNet = Arrondir(ht - resultat.RemiseValeur.Value);
            if (!liste.All(l => l.TauxTaxe.HasValue && l.Taxe.HasValue)) return resultat;
            if (resultat.RemiseValeur == 0m)
                resultat.Taxe = liste.Sum(l => l.Taxe.Value);
            else
            {
                // Répartir au centime par taux selon les plus forts restes (ordre stable).
                var groupes = liste.GroupBy(l => l.TauxTaxe.Value).OrderBy(g => g.Key)
                    .Select(g => new GroupeTaxe { Taux = g.Key, HT = g.Sum(l => l.HT.Value) }).ToList();
                foreach (var groupe in groupes)
                {
                    decimal exacte = resultat.RemiseValeur.Value * groupe.HT / ht;
                    groupe.Remise = Math.Floor(exacte * 100m) / 100m;
                    groupe.Reste = exacte - groupe.Remise;
                }
                int centimes = (int)Math.Round((resultat.RemiseValeur.Value - groupes.Sum(g => g.Remise)) * 100m);
                foreach (var groupe in groupes.OrderByDescending(g => g.Reste).ThenBy(g => g.Taux).Take(centimes))
                    groupe.Remise += 0.01m;
                resultat.Taxe = groupes.Sum(g => Arrondir((g.HT - g.Remise) * g.Taux / 100m));
            }
            resultat.TTC = resultat.HTNet + resultat.Taxe;
            return resultat;
        }

        private sealed class GroupeTaxe
        {
            internal decimal Taux, HT, Remise, Reste;
        }
    }
}
