using System;

namespace Vindilog.Plugins.Common.Calcul
{
    public sealed class ConfigurationTotauxParent
    {
        public string TableParent { get; }
        public string TableLigne { get; }
        public string CleLigne { get; }
        public string LookupParent { get; }
        public string Quantite { get; }
        public string MontantHT { get; }
        public string Cout { get; }
        public string TauxTaxe { get; }
        public string Taxe { get; }

        public ConfigurationTotauxParent(string tableParent, string tableLigne,
            string cleLigne, string lookupParent, string quantite, string montantHT,
            string cout, string tauxTaxe, string taxe)
        {
            foreach (var nom in new[] { tableParent, tableLigne, cleLigne, lookupParent,
                quantite, montantHT, cout, tauxTaxe, taxe })
                if (string.IsNullOrWhiteSpace(nom)) throw new ArgumentException("Nom de champ/table manquant.");
            TableParent = tableParent; TableLigne = tableLigne; CleLigne = cleLigne;
            LookupParent = lookupParent; Quantite = quantite; MontantHT = montantHT;
            Cout = cout; TauxTaxe = tauxTaxe; Taxe = taxe;
        }
    }
}
