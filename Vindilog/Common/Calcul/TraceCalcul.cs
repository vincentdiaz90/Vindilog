using System;
using System.Globalization;
using System.Linq;
using Microsoft.Xrm.Sdk;

namespace Vindilog.Plugins.Common.Calcul
{
    internal static class TraceCalcul
    {
        private static readonly string[] EntreesLigne = {
            "vdl_devisid", "vdl_produitid", "transactioncurrencyid", "statecode",
            "vdl_quantite", "vdl_coutrevientunitaire", "vdl_prixbaseht",
            "vdl_isremiseen", "vdl_remisepourcentage", "vdl_remisevaleur",
            "vdl_codetaxeid", "vdl_tauxtaxeapplique"
        };

        internal static void Contexte(ITracingService trace, IPluginExecutionContext context)
        {
            if (trace == null) return;
            trace.Trace("[Calcul] Message={0}; Stage={1}; Mode={2}; Depth={3}; Entity={4}; Id={5}; Correlation={6}",
                context.MessageName, context.Stage, context.Mode, context.Depth,
                context.PrimaryEntityName, context.PrimaryEntityId, context.CorrelationId);
            trace.Trace("[Calcul] Alias PreImages=[{0}]; PostImages=[{1}]",
                string.Join(",", context.PreEntityImages.Keys), string.Join(",", context.PostEntityImages.Keys));
            var target = Commun.GetTarget(context);
            var pre = Commun.GetPreImage(context);
            trace.Trace("[Calcul] Target colonnes=[{0}]; PreImage 'Image' colonnes=[{1}]",
                target == null ? "pas de Target Entity" : string.Join(",", target.Attributes.Keys.OrderBy(k => k)),
                pre == null ? "IMAGE ABSENTE" : string.Join(",", pre.Attributes.Keys.OrderBy(k => k)));
            if (context.PrimaryEntityName != "vdl_produitdevis") return;
            foreach (var champ in EntreesLigne)
            {
                var source = target != null && target.Contains(champ) ? target : pre;
                trace.Trace("[Entree] {0}={1}; source={2}", champ,
                    source == null || !source.Contains(champ) ? "ABSENT" : Valeur(source[champ]),
                    source == target && target != null ? "Target" : "PreImage");
            }
            trace.Trace("[Calcul] ABSENT signifie non fourni : colonne non sélectionnée dans l'image OU valeur vide en base. NULL signifie explicitement fourni vide.");
        }

        internal static void Etape(ITracingService trace, string nom, Entity target, Action calcul)
        {
            if (trace == null) { calcul(); return; }
            var avant = target.Attributes.ToDictionary(a => a.Key, a => Valeur(a.Value));
            trace.Trace("[Calcul] DEBUT {0}", nom);
            try { calcul(); }
            catch (Exception ex)
            {
                trace.Trace("[Calcul] ECHEC {0}: {1}: {2}", nom, ex.GetType().Name, ex.Message);
                throw;
            }
            foreach (var attribut in target.Attributes.OrderBy(a => a.Key))
            {
                string ancienne;
                string valeur = Valeur(attribut.Value);
                if (!avant.TryGetValue(attribut.Key, out ancienne) || ancienne != valeur)
                    trace.Trace("[Calcul] {0}: {1}={2}", nom, attribut.Key, valeur);
            }
            trace.Trace("[Calcul] FIN {0}", nom);
        }

        internal static void DiagnosticLigne(ITracingService trace, Entity target, Entity pre)
        {
            if (trace == null) return;
            Func<string, object> lire = champ => target.Contains(champ) ? target[champ]
                : pre != null && pre.Contains(champ) ? pre[champ] : null;
            var quantite = lire("vdl_quantite") as decimal?;
            if (!quantite.HasValue || quantite.Value == 0m)
                trace.Trace("[Calcul] Effacement attendu : quantité absente, NULL ou zéro.");
            else if (lire("vdl_coutrevientunitaire") == null || lire("vdl_prixbaseht") == null)
                trace.Trace("[Calcul] Effacement attendu : coût unitaire ou prix catalogue indisponible. Le code actuel efface les bases puis les montants dépendants. Vérifier les colonnes de la PreImage et les valeurs en base.");
        }

        internal static string Valeur(object valeur)
        {
            if (valeur == null) return "NULL";
            if (valeur is Money money) return money.Value.ToString(CultureInfo.InvariantCulture);
            if (valeur is EntityReference reference) return reference.LogicalName + ":" + reference.Id;
            if (valeur is OptionSetValue option) return option.Value.ToString(CultureInfo.InvariantCulture);
            if (valeur is decimal || valeur is bool || valeur is int || valeur is Guid)
                return Convert.ToString(valeur, CultureInfo.InvariantCulture);
            // Ne pas journaliser les noms/descriptions ou autres contenus libres.
            return "(" + valeur.GetType().Name + ")";
        }
    }
}
