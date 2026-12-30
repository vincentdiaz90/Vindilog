using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Vindilog.Plugins;
using Vindilog.Plugins.Common.Calcul;

internal static class Program
{
    private static int count;
    private static readonly Guid Currency = Guid.NewGuid();
    private static readonly ConfigurationTotauxParent Config = new ConfigurationTotauxParent(
        "vdl_devis", "vdl_produitdevis", "vdl_produitdevisid", "vdl_devisid", "vdl_quantite",
        "vdl_prixbaseglobalhtaffecte", "vdl_coutrevienttotal", "vdl_tauxtaxeapplique", "vdl_taxe");

    private static void Main()
    {
        Run("Remises successives 10% puis 20%, marge et taxe", () => {
            var remise = CalculRemise.Calculer(200m, true, 10m);
            var ligne = CalculLigne.CalculerPrixApplique(2m, 200m, remise.Valeur);
            var r = CalculDocument.Calculer(new[] { new LigneDocument(ligne.TotalAppliqueHT, 100m, 20m, 36m) }, true, 20m);
            Equal(180m, r.HTAvantRemise); Equal(144m, r.HTNet); Equal(28.8m, r.Taxe);
            Equal(172.8m, r.TTC); Equal(44m, r.Marge); Equal(44m, r.TauxMarge); Equal(30.56m, r.TauxMarque);
        });
        Run("Remise en valeur et plusieurs taux", () => {
            var r = CalculDocument.Calculer(new[] { new LigneDocument(100m, 50m, 20m, 20m), new LigneDocument(100m, 50m, 10m, 10m) }, false, 50m);
            Equal(150m, r.HTNet); Equal(22.5m, r.Taxe); Equal(25m, r.RemisePourcentage);
        });
        Run("Répartition du centime stable entre taux", () => {
            var lignes = new[] { new LigneDocument(.05m, 0m, 10m, .01m), new LigneDocument(.05m, 0m, 20m, .01m) };
            var a = CalculDocument.Calculer(lignes, false, .01m);
            var b = CalculDocument.Calculer(lignes.Reverse(), false, .01m);
            Equal(.09m, a.HTNet); Equal(.01m, a.Taxe); Equal(a.TTC, b.TTC);
        });
        Run("Sans remise, conserver la somme des taxes arrondies des lignes", () => {
            var r = CalculDocument.Calculer(new[] { new LigneDocument(.03m, 0m, 20m, .01m), new LigneDocument(.03m, 0m, 20m, .01m) }, false, null);
            Equal(.02m, r.Taxe); Equal(.08m, r.TTC);
        });
        Run("Taxe manquante ne vaut pas exonération", () => {
            var r = CalculDocument.Calculer(new[] { new LigneDocument(100m, 50m, null, null) }, true, 10m);
            Equal(90m, r.HTNet); Equal(null, r.Taxe); Equal(null, r.TTC);
        });
        Run("Document incomplet et dénominateurs nuls", () => {
            var r = CalculDocument.Calculer(new[] { new LigneDocument(null, 10m, 20m, null) }, false, null);
            Equal(null, r.HTNet); Equal(null, r.TauxMarge);
            r = CalculDocument.Calculer(new[] { new LigneDocument(10m, 0m, 0m, 0m) }, false, null);
            Equal(null, r.TauxMarge); Equal(100m, r.TauxMarque);
        });
        Run("Devis vide et remise conservable", () => {
            var r = CalculDocument.Calculer(new LigneDocument[0], false, 30m);
            Equal(0m, r.HTNet); Equal(0m, r.TTC); Equal(0m, r.Cout); Equal(null, r.TauxMarque);
        });
        Run("Remise 100%", () => {
            var r = CalculDocument.Calculer(new[] { new LigneDocument(100m, 50m, 20m, 20m) }, true, 100m);
            Equal(0m, r.TTC); Equal(-50m, r.Marge); Equal(null, r.TauxMarque);
        });
        Run("Remises invalides rejetées", () => {
            var lignes = new[] { new LigneDocument(100m, 50m, 20m, 20m) };
            Throws<ArgumentException>(() => CalculDocument.Calculer(lignes, true, 101m));
            Throws<ArgumentException>(() => CalculDocument.Calculer(lignes, false, 101m));
            Throws<ArgumentException>(() => CalculDocument.Calculer(lignes, false, -1m));
        });
        Run("Pagination, filtres et devise", () => {
            var s = new FakeService { PageSize = 1 }; var p = Parent(); s.Put(p);
            s.Put(Line(p.Id, 10m)); s.Put(Line(p.Id, 20m));
            var inactive = Line(p.Id, 999m); inactive["statecode"] = new OptionSetValue(1); s.Put(inactive);
            s.Put(Line(Guid.NewGuid(), 999m));
            var r = ConsolidationParent.CalculerTotauxParent(s, p.ToEntityReference(), p.GetAttributeValue<EntityReference>("transactioncurrencyid"), Config, false, null);
            Equal(30m, r.HTNet); Equal(2m, s.PageCalls);
            var incompatible = Line(p.Id, 1m); incompatible["transactioncurrencyid"] = new EntityReference("transactioncurrency", Guid.NewGuid()); s.Put(incompatible);
            Throws<InvalidPluginExecutionException>(() => ConsolidationParent.CalculerTotauxParent(s, p.ToEntityReference(), p.GetAttributeValue<EntityReference>("transactioncurrencyid"), Config, false, null));
        });
        Run("Plugin ligne : remise, effacement, quantité zéro, indicateur protégé", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var pre = Line(p.Id, 100m); var target = new Entity("vdl_produitdevis", pre.Id);
            target["vdl_isremiseen"] = true; target["vdl_remisepourcentage"] = 10m;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, pre);
            Equal(90m, target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte").Value);
            Assert(target.GetAttributeValue<bool>("vdl_isremise"), "indicateur true");
            Merge(pre, target);
            target = new Entity(pre.LogicalName, pre.Id); target["vdl_remisepourcentage"] = null; target["vdl_isremise"] = true;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, pre);
            Assert(!target.GetAttributeValue<bool>("vdl_isremise"), "indicateur false"); Equal(100m, target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte").Value);
            Merge(pre, target);
            target = new Entity(pre.LogicalName, pre.Id); target["vdl_quantite"] = 0m;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, pre);
            Assert(target["vdl_prixbaseglobalhtaffecte"] == null && target["vdl_prixttc"] == null, "montants effacés");
            target["vdl_remisepourcentage"] = -1m;
            Throws<InvalidPluginExecutionException>(() => Execute(new ProduitDevis(null, null), s, "Update", 20, target, pre));
        });
        Run("Plugin ligne Create : catalogue, devise parent et indicateur", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var produit = new Entity("vdl_produit", Guid.NewGuid()); produit["vdl_coutrevient"] = new Money(30m); produit["vdl_prixhtunitaire"] = new Money(100m); s.Put(produit);
            var target = new Entity("vdl_produitdevis", Guid.NewGuid()); target["vdl_devisid"] = p.ToEntityReference();
            target["vdl_produitid"] = produit.ToEntityReference(); target["vdl_quantite"] = 2m;
            target["vdl_isremiseen"] = false; target["vdl_remisevaleur"] = 20m;
            Execute(new ProduitDevis(null, null), s, "Create", 20, target);
            Equal(180m, target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte").Value);
            Assert(target.GetAttributeValue<bool>("vdl_isremise"), "remise en valeur");
            Assert(target.GetAttributeValue<EntityReference>("transactioncurrencyid").Id == Currency, "devise héritée");
        });
        Run("Plugin devis : Target partiel, saisie préservée, sans récursion", () => {
            var s = new FakeService(); var p = Parent(); p["vdl_isremiseen"] = true; p["vdl_remisepourcentage"] = 10m; s.Put(p); s.Put(Line(p.Id, 100m));
            var target = new Entity("vdl_devis", p.Id); target["vdl_remisepourcentage"] = 20m;
            Execute(new Devis(null, null), s, "Update", 20, target);
            Equal(80m, target.GetAttributeValue<Money>("vdl_prixhtnet").Value); Equal(20m, target.GetAttributeValue<decimal>("vdl_remisepourcentage")); Equal(0m, s.UpdateCalls);
            target = new Entity("vdl_devis", p.Id); target["vdl_remisepourcentage"] = null;
            Execute(new Devis(null, null), s, "Update", 20, target);
            Equal(100m, target.GetAttributeValue<Money>("vdl_prixhtnet").Value); Assert(target["vdl_remisevaleur"] == null, "équivalent effacé");
        });
        Run("Create/Delete lignes, dernière suppression et mise à jour idempotente", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p); var l = Line(p.Id, 100m); s.Put(l);
            Execute(new ProduitDevis(null, null), s, "Create", 40, l);
            Equal(100m, p.GetAttributeValue<Money>("vdl_prixhtnet").Value); Equal(1m, s.UpdateCalls);
            Assert(s.Traces.Any(t => t.Contains("DEBUT UpdateParentTotals")), "entrée PostOperation tracée");
            Assert(s.Traces.Any(t => t.Contains("SUCCES service.Update parent")), "écriture parent tracée");
            Execute(new ProduitDevis(null, null), s, "Update", 40, new Entity(l.LogicalName, l.Id), l);
            Equal(1m, s.UpdateCalls);
            Assert(s.Traces.Any(t => t.Contains("AUCUNE ECRITURE : tous les totaux")), "totaux inchangés tracés");
            s.Rows.Remove(l.Id); Execute(new ProduitDevis(null, null), s, "Delete", 40, l.ToEntityReference(), l);
            Equal(0m, p.GetAttributeValue<Money>("vdl_prixhtnet").Value); Equal(0m, p.GetAttributeValue<Money>("vdl_prixttc").Value);
        });
        Run("Changement de parent, détachement et désactivation", () => {
            var s = new FakeService(); var a = Parent(); var b = Parent(); s.Put(a); s.Put(b);
            var avant = Line(a.Id, 100m); var apres = Copy(avant); apres["vdl_devisid"] = b.ToEntityReference(); s.Put(apres);
            var target = new Entity(apres.LogicalName, apres.Id); target["vdl_devisid"] = b.ToEntityReference();
            Execute(new ProduitDevis(null, null), s, "Update", 40, target, avant);
            Equal(0m, a.GetAttributeValue<Money>("vdl_prixhtnet").Value); Equal(100m, b.GetAttributeValue<Money>("vdl_prixhtnet").Value);
            avant = Copy(apres); apres["statecode"] = new OptionSetValue(1);
            target = new Entity(apres.LogicalName, apres.Id); target["statecode"] = new OptionSetValue(1);
            Execute(new ProduitDevis(null, null), s, "Update", 40, target, avant);
            Equal(0m, b.GetAttributeValue<Money>("vdl_prixhtnet").Value);
            apres["statecode"] = new OptionSetValue(0); Execute(new ProduitDevis(null, null), s, "Update", 40, new Entity(apres.LogicalName, apres.Id), avant);
            Equal(100m, b.GetAttributeValue<Money>("vdl_prixhtnet").Value);
            avant = Copy(apres); apres["vdl_devisid"] = null;
            target = new Entity(apres.LogicalName, apres.Id); target["vdl_devisid"] = null;
            Execute(new ProduitDevis(null, null), s, "Update", 40, target, avant);
            Equal(0m, b.GetAttributeValue<Money>("vdl_prixhtnet").Value);
        });
        Run("Création devis sans ligne : saisie conservée, totaux à zéro", () => {
            var target = Parent(); target["vdl_remisevaleur"] = 30m;
            target["vdl_prixvente"] = new Money(999m);
            Execute(new Devis(null, null), new FakeService(), "Create", 20, target);
            Equal(30m, target.GetAttributeValue<decimal>("vdl_remisevaleur"));
            Equal(0m, target.GetAttributeValue<Money>("vdl_prixvente").Value);
        });
        Run("Remise globale en valeur excessive : erreur avant écriture", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p); s.Put(Line(p.Id, 100m));
            var target = new Entity(p.LogicalName, p.Id); target["vdl_remisevaleur"] = 101m;
            Throws<InvalidPluginExecutionException>(() => Execute(new Devis(null, null), s, "Update", 20, target));
            Equal(0m, s.UpdateCalls);
        });
        Run("Quantité vide/zéro exclue et devise du parent protégée", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var l = Line(p.Id, 999m); l["vdl_quantite"] = null; s.Put(l);
            l = Line(p.Id, 888m); l["vdl_quantite"] = 0m; s.Put(l);
            var r = ConsolidationParent.CalculerTotauxParent(s, p.ToEntityReference(), p.GetAttributeValue<EntityReference>("transactioncurrencyid"), Config, false, null);
            Equal(0m, r.HTNet);
            s.Put(Line(p.Id, 100m));
            var target = new Entity(p.LogicalName, p.Id); target["transactioncurrencyid"] = new EntityReference("transactioncurrency", Guid.NewGuid());
            Throws<InvalidPluginExecutionException>(() => Execute(new Devis(null, null), s, "Update", 20, target));
        });
        Run("Image incomplète : utiliser les prix enregistrés, pas le catalogue", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var ligne = Line(p.Id, 100m); s.Put(ligne);
            var image = new Entity(ligne.LogicalName, ligne.Id); image["vdl_produitid"] = ligne["vdl_produitid"];
            var target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_quantite"] = 2m;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, image);
            Equal(200m, target.GetAttributeValue<Money>("vdl_prixbaseglobalht").Value);
            Assert(s.Traces.Any(t => t.Contains("lecture de la ligne")), "lecture de secours tracée");
            Assert(!s.Traces.Any(t => t.Contains("copie des seuls prix")), "aucune reprise du catalogue");
        });
        Run("Cas signalé : ligne vide, catalogue 150/200, quantité 2, remise 50%, taxe 10%", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var ligne = Line(p.Id, 200m); ligne.Attributes.Remove("vdl_prixbaseht"); ligne.Attributes.Remove("vdl_coutrevientunitaire");
            ligne["vdl_isremiseen"] = true; ligne["vdl_remisepourcentage"] = 50m; ligne["vdl_tauxtaxeapplique"] = 10m; s.Put(ligne);
            var produit = new Entity("vdl_produit", ligne.GetAttributeValue<EntityReference>("vdl_produitid").Id);
            produit["vdl_coutrevient"] = new Money(150m); produit["vdl_prixhtunitaire"] = new Money(200m); s.Put(produit);
            var target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_quantite"] = 2m;
            foreach (var nom in new[] { "vdl_coutrevienttotal", "vdl_prixbaseglobalht", "vdl_prixbaseglobalhtaffecte", "vdl_prixttc", "vdl_taxe", "vdl_remisevaleur" }) target[nom] = null;
            Execute(new ProduitDevis(null, null), s, "Update", 10, target, ligne);
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne);
            Equal(150m, target.GetAttributeValue<Money>("vdl_coutrevientunitaire").Value);
            Equal(200m, target.GetAttributeValue<Money>("vdl_prixbaseht").Value);
            Equal(300m, target.GetAttributeValue<Money>("vdl_coutrevienttotal").Value);
            Equal(400m, target.GetAttributeValue<Money>("vdl_prixbaseglobalht").Value);
            Equal(200m, target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte").Value);
            Equal(20m, target.GetAttributeValue<Money>("vdl_taxe").Value);
            Equal(220m, target.GetAttributeValue<Money>("vdl_prixttc").Value);
            Assert(target.GetAttributeValue<bool>("vdl_isremise"), "remise appliquée");
            Assert(s.Traces.Any(t => t.Contains("copie des seuls prix manquants")), "initialisation tracée");
            Merge(ligne, target);
            Execute(new ProduitDevis(null, null), s, "Update", 40, target, ligne);
            Equal(220m, p.GetAttributeValue<Money>("vdl_prixttc").Value);
            // Le catalogue change ; un changement ultérieur de quantité garde les prix historiques.
            produit["vdl_prixhtunitaire"] = new Money(999m);
            target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_quantite"] = 3m;
            target["vdl_produitid"] = ligne["vdl_produitid"]; target["vdl_prixbaseht"] = null;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne);
            Equal(200m, target.GetAttributeValue<Money>("vdl_prixbaseht").Value);
            Equal(300m, target.GetAttributeValue<Money>("vdl_prixbaseglobalhtaffecte").Value);
        });
        Run("Un seul prix manquant : conserver l'autre prix et refuser un catalogue incomplet", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p);
            var ligne = Line(p.Id, 75m); ligne.Attributes.Remove("vdl_coutrevientunitaire"); s.Put(ligne);
            var produit = new Entity("vdl_produit", ligne.GetAttributeValue<EntityReference>("vdl_produitid").Id);
            produit["vdl_coutrevient"] = new Money(30m); produit["vdl_prixhtunitaire"] = new Money(999m); s.Put(produit);
            var target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_quantite"] = 2m;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne);
            Equal(150m, target.GetAttributeValue<Money>("vdl_prixbaseglobalht").Value);
            Equal(60m, target.GetAttributeValue<Money>("vdl_coutrevienttotal").Value);
            produit.Attributes.Remove("vdl_coutrevient");
            target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_quantite"] = 2m;
            Throws<InvalidPluginExecutionException>(() => Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne));
            Assert(!target.Contains("vdl_prixbaseglobalht"), "pas d'effacement de totaux avant l'erreur");
        });
        Run("Changement réel de produit : renouveler les deux copies", () => {
            var s = new FakeService(); var p = Parent(); s.Put(p); var ligne = Line(p.Id, 75m); s.Put(ligne);
            var produit = new Entity("vdl_produit", Guid.NewGuid()); produit["vdl_coutrevient"] = new Money(150m); produit["vdl_prixhtunitaire"] = new Money(200m); s.Put(produit);
            var target = new Entity(ligne.LogicalName, ligne.Id); target["vdl_produitid"] = produit.ToEntityReference();
            target["vdl_prixbaseht"] = null; target["vdl_coutrevientunitaire"] = null;
            Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne);
            Equal(200m, target.GetAttributeValue<Money>("vdl_prixbaseht").Value);
            Equal(150m, target.GetAttributeValue<Money>("vdl_coutrevientunitaire").Value);
        });
        Run("Consolidation sans parent : sortie explicite dans les traces", () => {
            var s = new FakeService(); var l = Line(Guid.NewGuid(), 100m); l["vdl_devisid"] = null;
            Execute(new ProduitDevis(null, null), s, "Create", 40, l);
            Equal(0m, s.UpdateCalls);
            Assert(s.Traces.Any(t => t.Contains("AUCUNE ECRITURE : aucun devis parent")), "absence parent tracée");
        });
        Run("Indicateur remise : montant positif, zéro, effacement et modification isolée", () => {
            var s = new FakeService(); var p = Parent(); p["vdl_remisevaleur"] = 10m; s.Put(p);
            var ligne = Line(p.Id, 100m); ligne["vdl_isremiseen"] = false; s.Put(ligne);
            foreach (decimal? montant in new decimal?[] { 20m, 0m, 30m, null })
            {
                var target = new Entity(ligne.LogicalName, ligne.Id);
                target["vdl_remisevaleur"] = montant;
                Execute(new ProduitDevis(null, null), s, "Update", 20, target, ligne);
                Assert(target.GetAttributeValue<bool>("vdl_isremise") == (montant > 0m), "indicateur selon remise active");
                Merge(ligne, target);
            }
            var indicateurSeul = new Entity(ligne.LogicalName, ligne.Id); indicateurSeul["vdl_isremise"] = true;
            Execute(new ProduitDevis(null, null), s, "Update", 20, indicateurSeul, ligne);
            Assert(!indicateurSeul.GetAttributeValue<bool>("vdl_isremise"), "indicateur recalculé, remise globale sans effet");
            Assert(s.Traces.Any(t => t.Contains("[RemiseLigne] vdl_isremise=True")), "trace true");
            Assert(s.Traces.Any(t => t.Contains("[RemiseLigne] vdl_isremise=False")), "trace false");
        });
        Run("Image requise pour Delete", () => {
            Throws<InvalidPluginExecutionException>(() => Execute(new ProduitDevis(null, null), new FakeService(), "Delete", 40, new EntityReference("vdl_produitdevis", Guid.NewGuid())));
        });
        Run("API rentabilité : marge et arrondi du taux sur un devis isolé", () => {
            var db = new FakeService();
            var devis = Parent();
            devis["vdl_prixvente"] = new Money(300m);
            devis["vdl_coutrevient"] = new Money(200m);
            var ligne = Line(devis.Id, 300m);
            ligne["vdl_coutrevienttotal"] = ligne["vdl_coutrevientunitaire"] = new Money(200m);
            db.Put(ligne);
            db.Put(devis);

            var result = CalculerMarge(db, devis.Id);
            Equal(100m, (decimal)result["Marge"]);
            Equal(33.33m, (decimal)result["TauxRentabilite"]);
            Equal(100m, devis.GetAttributeValue<Money>("vdl_marge").Value);
            Equal(33.33m, devis.GetAttributeValue<decimal>("vdl_tauxrentabilite"));
            Equal(300m, devis.GetAttributeValue<Money>("vdl_prixvente").Value);
            Assert(db.UpdateCalls == 1, "Une seule mise à jour du devis attendue");
        });
        Run("API rentabilité : vente à perte", () => {
            var db = new FakeService();
            var devis = Parent();
            devis["vdl_prixvente"] = new Money(80m);
            devis["vdl_coutrevient"] = new Money(100m);
            var ligne = Line(devis.Id, 80m);
            ligne["vdl_coutrevienttotal"] = ligne["vdl_coutrevientunitaire"] = new Money(100m);
            db.Put(ligne);
            db.Put(devis);
            var result = CalculerMarge(db, devis.Id);
            Equal(-20m, (decimal)result["Marge"]);
            Equal(-25m, (decimal)result["TauxRentabilite"]);
            Equal(-20m, devis.GetAttributeValue<Money>("vdl_marge").Value);
            Equal(-25m, devis.GetAttributeValue<decimal>("vdl_tauxrentabilite"));
        });
        Run("API rentabilité : aucune écriture si les entrées sont invalides", () => {
            var db = new FakeService();
            var devis = Parent();
            db.Put(devis);
            RefusRentabilite(db, Guid.Empty, "Le paramètre DevisId est invalide.");
            RefusRentabilite(db, devis.Id, "Le prix de vente et le coût de revient sont obligatoires.");
            devis["vdl_coutrevient"] = new Money(10m);
            foreach (var prix in new[] { 0m, -5m }) {
                devis["vdl_prixvente"] = new Money(prix);
                RefusRentabilite(db, devis.Id, "Le prix de vente doit être supérieur à zéro.");
            }
            Assert(db.UpdateCalls == 0, "Écriture sur un devis invalide");
        });
        Console.WriteLine("SUCCES : " + count + " scenarios hors ligne.");
    }

    private static ParameterCollection CalculerMarge(FakeService db, Guid id)
    {
        var input = new ParameterCollection { { "DevisId", id } };
        var output = new ParameterCollection();
        var user = Guid.NewGuid();
        var proxy = new InterfaceProxy(typeof(IPluginExecutionContext), call => {
            switch (call.MethodName) {
                case "get_InputParameters": return input;
                case "get_OutputParameters": return output;
                case "get_UserId": return user;
                default: throw new NotSupportedException(call.MethodName);
            }
        });
        var context = (IPluginExecutionContext)proxy.GetTransparentProxy();
        new CalculerRentabilite().Execute(new Provider(db, context));
        return output;
    }

    private static void RefusRentabilite(FakeService db, Guid id, string message)
    {
        try { CalculerMarge(db, id); }
        catch (InvalidPluginExecutionException ex) {
            Assert(ex.Message == message, "Motif inattendu : " + ex.Message);
            return;
        }
        throw new Exception("Le calcul aurait dû échouer");
    }

    private static void Run(string nom, Action action) { action(); count++; Console.WriteLine("OK " + nom); }
    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Equal(decimal? attendu, decimal? obtenu) { Assert(attendu == obtenu, "Attendu " + attendu + ", obtenu " + obtenu); }
    private static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception("Exception attendue : " + typeof(T).Name); }
    private static Entity Parent() { var e = new Entity("vdl_devis", Guid.NewGuid()); e["transactioncurrencyid"] = new EntityReference("transactioncurrency", Currency); return e; }
    private static Entity Line(Guid parent, decimal ht)
    {
        var e = new Entity("vdl_produitdevis", Guid.NewGuid()); e["vdl_devisid"] = new EntityReference("vdl_devis", parent);
        e["vdl_produitid"] = new EntityReference("vdl_produit", Guid.NewGuid()); e["statecode"] = new OptionSetValue(0);
        e["transactioncurrencyid"] = new EntityReference("transactioncurrency", Currency); e["vdl_quantite"] = 1m;
        e["vdl_prixbaseglobalhtaffecte"] = new Money(ht); e["vdl_prixbaseht"] = new Money(ht);
        e["vdl_coutrevienttotal"] = new Money(5m); e["vdl_coutrevientunitaire"] = new Money(5m);
        e["vdl_tauxtaxeapplique"] = 20m; e["vdl_codetaxeid"] = new EntityReference("vdl_codetaxe", Guid.NewGuid());
        e["vdl_taxe"] = new Money(CalculDocument.Arrondir(ht * .2m)); return e;
    }
    private static Entity Copy(Entity e) { var c = new Entity(e.LogicalName, e.Id); Merge(c, e); return c; }
    private static void Merge(Entity e, Entity modifications) { foreach (var a in modifications.Attributes) e[a.Key] = a.Value; }

    internal static void Execute(IPlugin plugin, FakeService service, string message, int stage, object target, Entity pre = null)
    {
        var reference = target as EntityReference ?? ((Entity)target).ToEntityReference();
        if (message == "Update" && stage < 40 && pre != null && !service.Rows.ContainsKey(pre.Id)) service.Put(Copy(pre));
        var images = new EntityImageCollection(); if (pre != null) images["Image"] = pre;
        var values = new Dictionary<string, object> {
            { "InputParameters", new ParameterCollection { { "Target", target } } },
            { "PreEntityImages", images }, { "PostEntityImages", new EntityImageCollection() },
            { "MessageName", message }, { "Stage", stage }, { "Mode", 0 }, { "PrimaryEntityName", reference.LogicalName },
            { "PrimaryEntityId", reference.Id }, { "UserId", Guid.NewGuid() }, { "Depth", 1 },
            { "CorrelationId", Guid.NewGuid() }, { "InitiatingUserId", Guid.NewGuid() }
        };
        var context = new InterfaceProxy(typeof(IPluginExecutionContext), call => {
            object v; return values.TryGetValue(call.MethodName.Substring(4), out v) ? v : null;
        }).GetTransparentProxy();
        plugin.Execute(new Provider(service, (IPluginExecutionContext)context));
    }

    internal sealed class FakeService : IOrganizationService
    {
        internal Dictionary<Guid, Entity> Rows = new Dictionary<Guid, Entity>();
        internal int PageSize = 5000, PageCalls, UpdateCalls;
        internal List<string> Traces = new List<string>();
        internal void Put(Entity e) { Rows[e.Id] = e; }
        public Entity Retrieve(string name, Guid id, ColumnSet columns)
        {
            var source = Rows[id]; Assert(source.LogicalName == name, "table incorrecte");
            var result = new Entity(name, id);
            foreach (var key in columns.Columns) if (source.Contains(key)) result[key] = source[key];
            return result;
        }
        public EntityCollection RetrieveMultiple(QueryBase queryBase)
        {
            PageCalls++; var q = (QueryExpression)queryBase;
            Assert(q.Orders.Count == 1 && q.Orders[0].AttributeName == "vdl_produitdevisid", "ordre de pagination");
            Assert(q.Criteria.Conditions.Any(c => c.AttributeName == "statecode" && (int)c.Values[0] == 0), "filtre actif");
            var parent = (Guid)q.Criteria.Conditions.Single(c => c.AttributeName == "vdl_devisid").Values[0];
            var all = Rows.Values.Where(e => e.LogicalName == q.EntityName && e.GetAttributeValue<EntityReference>("vdl_devisid")?.Id == parent && e.GetAttributeValue<OptionSetValue>("statecode")?.Value == 0).OrderBy(e => e.Id).ToList();
            int start = (q.PageInfo.PageNumber - 1) * PageSize;
            if (start > 0) Assert(q.PageInfo.PagingCookie == "cookie", "cookie de pagination");
            var result = new EntityCollection();
            foreach (var row in all.Skip(start).Take(PageSize)) result.Entities.Add(Retrieve(row.LogicalName, row.Id, q.ColumnSet));
            result.MoreRecords = start + PageSize < all.Count; result.PagingCookie = "cookie"; return result;
        }
        public void Update(Entity entity)
        {
            UpdateCalls++; Assert(UpdateCalls < 20, "récursion");
            // Simuler le PreOperation du devis déclenché par l'écriture depuis une ligne.
            if (entity.LogicalName == "vdl_devis") Program.Execute(new Devis(null, null), this, "Update", 20, entity);
            Merge(Rows[entity.Id], entity);
        }
        public Guid Create(Entity e) { throw new NotSupportedException(); }
        public void Delete(string n, Guid id) { throw new NotSupportedException(); }
        public OrganizationResponse Execute(OrganizationRequest r) { throw new NotSupportedException(); }
        public void Associate(string n, Guid id, Relationship r, EntityReferenceCollection e) { throw new NotSupportedException(); }
        public void Disassociate(string n, Guid id, Relationship r, EntityReferenceCollection e) { throw new NotSupportedException(); }
    }
    private sealed class Provider : IServiceProvider, IOrganizationServiceFactory, ITracingService
    {
        private readonly FakeService service; private readonly IPluginExecutionContext context;
        internal Provider(FakeService s, IPluginExecutionContext c) { service = s; context = c; }
        public object GetService(Type type) { if (type == typeof(IPluginExecutionContext)) return context; if (type == typeof(IOrganizationServiceFactory) || type == typeof(ITracingService)) return this; return null; }
        public IOrganizationService CreateOrganizationService(Guid? id) { return service; }
        public void Trace(string format, params object[] args) { service.Traces.Add(string.Format(format, args)); }
    }
    private sealed class InterfaceProxy : RealProxy
    {
        private readonly Func<IMethodCallMessage, object> handler;
        internal InterfaceProxy(Type type, Func<IMethodCallMessage, object> h) : base(type) { handler = h; }
        public override IMessage Invoke(IMessage message) { var call = (IMethodCallMessage)message; try { return new ReturnMessage(handler(call), null, 0, call.LogicalCallContext, call); } catch (Exception ex) { return new ReturnMessage(ex, call); } }
    }
}
