
import { Fragment, useEffect, useRef, useState } from "react";
import "./App.css";
import { Vdl_devisesService as DevisService } from "./generated/services/Vdl_devisesService";
import type { Vdl_devises } from "./generated/models/Vdl_devisesModel";
import { Vdl_produitdevisesService as ProduitDevisService } from "./generated/services/Vdl_produitdevisesService";
import type { Vdl_produitdevises } from "./generated/models/Vdl_produitdevisesModel";
import { Vdl_CalculerRentabiliteService as RentabiliteService } from "./generated/services/Vdl_CalculerRentabiliteService";
import {RemiseEditor, type Remise } from "./component/RemiseEditor.tsx";
import { FinancialField } from "./component/FinancialField";



type Devis = Pick<
  Vdl_devises,
  | "vdl_devisid"
  | "vdl_identifiant"
  | "vdl_prixvente"
  | "vdl_prixhtavantremise"
  | "vdl_prixhtnet"
  | "vdl_taxe"
  | "vdl_prixttc"
  | "vdl_coutrevient"
  | "vdl_marge"
  | "vdl_tauxrentabilite"
  | "vdl_tauxmarquepourcentage"
  | "vdl_tauxmargepourcentage"
  | "vdl_isremiseen"
  | "vdl_remisepourcentage"
  | "vdl_remisevaleur"
>;

type LigneDevis = Pick<
  Vdl_produitdevises,
  | "vdl_produitdevisid"
  | "vdl_identifiant"
  | "_vdl_devisid_value"
  | "vdl_quantite"
  | "vdl_prixbaseht"
  | "vdl_prixbasehtaffecte"
  | "vdl_prixbaseglobalht"
  | "vdl_prixbaseglobalhtaffecte"
  | "vdl_ecartenvaleur"
  | "vdl_ecartpourcentage"
  | "vdl_prixhtavecremise"
  | "vdl_tauxtaxeapplique"
  | "vdl_taxe"
  | "vdl_prixttc"
  | "vdl_coutrevientunitaire"
  | "vdl_coutrevienttotal"
  | "vdl_margehtunitaire"
  | "vdl_margeht"
  | "vdl_isremiseen"
  | "vdl_remisepourcentage"
  | "vdl_remisevaleur"
>;


function formatMontant(value?: number) {
  return value == null
    ? "—"
    : new Intl.NumberFormat("fr-FR", {
        maximumFractionDigits: 2
      }).format(value);
}

function App() {
  const [devis, setDevis] = useState<Devis[]>([]);
  const [loading, setLoading] = useState(true);
  const [erreur, setErreur] = useState<string | null>(null);

  const [devisSelectionneId, setDevisSelectionneId] =
    useState<string | null>(null);

  const [lignes, setLignes] = useState<LigneDevis[]>([]);
  const [chargementLignes, setChargementLignes] = useState(false);
  const [erreurLignes, setErreurLignes] = useState<string | null>(null);
  const [calculEnCours, setCalculEnCours] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [ligneEditionId, setLigneEditionId] = useState<string | null>(null);

  // Empêche qu'une ancienne requête remplace les lignes
  // d'un autre devis sélectionné entre-temps.
  const selectionVersion = useRef(0);
  const calculVerrou = useRef(false);

  const devisSelectionne = devis.find(
    d => d.vdl_devisid === devisSelectionneId
  );

  useEffect(() => {
    let actif = true;

    async function chargerDevis() {
      try {
        const result = await DevisService.getAll<Devis>({
          select: [
            "vdl_devisid",
            "vdl_identifiant",
            "vdl_prixvente",
            "vdl_coutrevient",
            "vdl_marge",
            "vdl_tauxrentabilite",
            "vdl_isremiseen",
            "vdl_remisepourcentage",
            "vdl_remisevaleur",
            "vdl_prixhtavantremise",
            "vdl_prixhtnet",
            "vdl_taxe",
            "vdl_prixttc",
            "vdl_tauxmarquepourcentage",
            "vdl_tauxmargepourcentage"
          ],
          filter: "statecode eq 0",
          orderBy: ["vdl_identifiant asc"],
          top: 20
        });

        if (actif) {
          if (!result.data) {
            throw new Error("Aucun résultat Dataverse reçu.");
          }

          setDevis(result.data);
        }
      } catch (error) {
        if (actif) {
          setErreur(
            error instanceof Error ? error.message : String(error)
          );
        }
      } finally {
        if (actif) setLoading(false);
      }
    }

    void chargerDevis();

    return () => {
      actif = false;
    };
  }, []);

  async function selectionnerDevis(devisId: string) {
    const version = ++selectionVersion.current;

    setDevisSelectionneId(devisId);
    setLigneEditionId(null);
    setLignes([]);
    setErreurLignes(null);
    setMessage(null);
    setChargementLignes(true);

    try {
      const result = await ProduitDevisService.getAll<LigneDevis>({
        select: [
          "vdl_produitdevisid",
          "vdl_identifiant",
          "vdl_quantite",
          "vdl_prixhtavecremise",
          "vdl_isremiseen",
          "vdl_remisepourcentage",
          "vdl_remisevaleur",
          "_vdl_devisid_value",
          "vdl_isremiseen",
          "vdl_remisepourcentage",
          "vdl_remisevaleur",
          "vdl_prixbaseht",
          "vdl_prixbasehtaffecte",
          "vdl_prixbaseglobalht",
          "vdl_prixbaseglobalhtaffecte",
          "vdl_ecartenvaleur",
          "vdl_ecartpourcentage",
          "vdl_tauxtaxeapplique",
          "vdl_taxe",
          "vdl_prixttc",
          "vdl_coutrevientunitaire",
          "vdl_coutrevienttotal",
          "vdl_margehtunitaire",
          "vdl_margeht"
        ],
        filter: `_vdl_devisid_value eq ${devisId} and statecode eq 0`,
        orderBy: ["vdl_identifiant asc"],
        top: 50
      });

      if (version !== selectionVersion.current) return;

      if (!result.data) {
        throw new Error("Impossible de récupérer les lignes.");
      }

      setLignes(result.data);
    } catch (error) {
      if (version === selectionVersion.current) {
        setErreurLignes(
          error instanceof Error ? error.message : String(error)
        );
      }
    } finally {
      if (version === selectionVersion.current) {
        setChargementLignes(false);
      }
    }
  }

  async function calculerRentabilite(devisId: string) {
    if (calculVerrou.current) return;

    calculVerrou.current = true;
    setCalculEnCours(devisId);
    setMessage(null);

    try {
      const result =
        await RentabiliteService.vdl_CalculerRentabilite(devisId);

      if (!result.data) {
        throw new Error("Aucune réponse de la Custom API.");
      }

      const marge = result.data["Marge"];
      const taux = result.data["TauxRentabilite"];

      if (typeof marge !== "number" || typeof taux !== "number") {
        throw new Error("Réponse inattendue de la Custom API.");
      }

      const actualisation = await DevisService.get<Devis>(devisId, {
        select: [
          "vdl_devisid",
          "vdl_identifiant",
          "vdl_prixvente",
          "vdl_coutrevient",
          "vdl_marge",
          "vdl_tauxrentabilite",
          "vdl_isremiseen",
          "vdl_remisepourcentage",
          "vdl_remisevaleur",
          "vdl_prixhtavantremise",
          "vdl_prixhtnet",
          "vdl_taxe",
          "vdl_prixttc",
          "vdl_tauxmarquepourcentage",
          "vdl_tauxmargepourcentage"
        ]
      });

      console.log("Devis relu depuis Dataverse :", actualisation);

      if (!actualisation.data) {
        throw new Error("Impossible de relire le devis.");
      }

      setDevis(anciens =>
        anciens.map(d =>
          d.vdl_devisid === devisId ? actualisation.data! : d
        )
      );

      setMessage("Rentabilité recalculée avec succès.");
    } catch (error) {
      setMessage(
        "Erreur : " +
          (error instanceof Error ? error.message : String(error))
      );
    } finally {
      calculVerrou.current = false;
      setCalculEnCours(null);
    }
  }

  async function enregistrerRemise( devisId: string, remise: Remise) {
    const devisActuel = devis.find(
      d => d.vdl_devisid === devisId
    );

    if (!devisActuel) {
      throw new Error("Devis introuvable.");
    }

    const modifications: {
      vdl_isremiseen?: boolean;
      vdl_remisepourcentage?: number;
      vdl_remisevaleur?: number;
    } = {};

    const nouveauPourcentage =
      remise.isPourcentage ? remise.valeur : 0;

    const nouvelleValeur =
      remise.isPourcentage ? 0 : remise.valeur;

    if (devisActuel.vdl_isremiseen !== remise.isPourcentage) {
      modifications.vdl_isremiseen = remise.isPourcentage;
    }

    if (
      (devisActuel.vdl_remisepourcentage ?? 0) !==
      nouveauPourcentage
    ) {
      modifications.vdl_remisepourcentage = nouveauPourcentage;
    }

    if (
      (devisActuel.vdl_remisevaleur ?? 0) !== nouvelleValeur
    ) {
      modifications.vdl_remisevaleur = nouvelleValeur;
    }

    if (Object.keys(modifications).length === 0) {
      return;
    }

    const resultat = await DevisService.update(
      devisId,
      modifications
    );

    console.log("Modifications envoyées :", modifications);
    console.log("Résultat Update Dataverse :", resultat);

    if (!resultat.success) {
      throw new Error(
        resultat.error?.message ??
        "La mise à jour Dataverse a échoué."
      );
    }

    // Relire les données réellement enregistrées.
    const actualisation = await DevisService.get<Devis>(
      devisId,
      {
        select: [
          "vdl_devisid",
          "vdl_identifiant",
          "vdl_prixvente",
          "vdl_coutrevient",
          "vdl_marge",
          "vdl_tauxrentabilite",
          "vdl_isremiseen",
          "vdl_remisepourcentage",
          "vdl_remisevaleur",
          "vdl_prixhtavantremise",
          "vdl_prixhtnet",
          "vdl_taxe",
          "vdl_prixttc",
          "vdl_tauxmarquepourcentage",
          "vdl_tauxmargepourcentage"
        ]
      }
    );

    console.log("Modifications envoyées :", modifications);
    console.log("Résultat Update Dataverse :", resultat);

    if (!actualisation.data) {
      throw new Error(
        "Remise envoyée, mais relecture Dataverse impossible."
      );
    }

    const devisActualise = actualisation.data;

    setDevis(anciens =>
      anciens.map(d =>
        d.vdl_devisid === devisId ? devisActualise : d
      )
    );
  }

  async function enregistrerRemiseLigne(ligneId: string, remise: Remise) {
    // 1. Retrouver la ligne concernée.
    const ligneActuelle = lignes.find(
      ligne => ligne.vdl_produitdevisid === ligneId
    );

    if (!ligneActuelle) {
      throw new Error("Produit de devis introuvable.");
    }

    // 2. Déterminer les valeurs à enregistrer.
    const nouveauPourcentage = remise.isPourcentage
      ? remise.valeur
      : 0;

    const nouvelleValeur = remise.isPourcentage
      ? 0
      : remise.valeur;

    // 3. Préparer uniquement les attributs modifiés.
    const modifications: {
      vdl_isremiseen?: boolean;
      vdl_remisepourcentage?: number;
      vdl_remisevaleur?: number;
    } = {};

    if (ligneActuelle.vdl_isremiseen !== remise.isPourcentage) {
      modifications.vdl_isremiseen = remise.isPourcentage;
    }

    if (
      (ligneActuelle.vdl_remisepourcentage ?? 0) !==
      nouveauPourcentage
    ) {
      modifications.vdl_remisepourcentage =
        nouveauPourcentage;
    }

    if (
      (ligneActuelle.vdl_remisevaleur ?? 0) !== nouvelleValeur
    ) {
      modifications.vdl_remisevaleur = nouvelleValeur;
    }

    // 4. Aucune modification : aucun appel Dataverse.
    if (Object.keys(modifications).length === 0) {
      return;
    }

    // 5. Enregistrer la remise sur la ligne.
    const resultat = await ProduitDevisService.update(
      ligneId,
      modifications
    );

    console.log("Modification remise ligne :", modifications);
    console.log("Résultat Update ligne :", resultat);

    if (!resultat.success) {
      throw new Error(
        resultat.error?.message ??
        "Impossible d'enregistrer la remise."
      );
    }

    // 6. Relire la ligne après enregistrement.
    const actualisation =
      await ProduitDevisService.get<LigneDevis>(
        ligneId,
        {
          select: [
            "vdl_produitdevisid",
            "vdl_identifiant",
            "_vdl_devisid_value",
            "vdl_quantite",
            "vdl_prixbaseht",
            "vdl_prixbasehtaffecte",
            "vdl_prixbaseglobalht",
            "vdl_prixbaseglobalhtaffecte",
            "vdl_ecartenvaleur",
            "vdl_ecartpourcentage",
            "vdl_prixhtavecremise",
            "vdl_tauxtaxeapplique",
            "vdl_taxe",
            "vdl_prixttc",
            "vdl_coutrevientunitaire",
            "vdl_coutrevienttotal",
            "vdl_margehtunitaire",
            "vdl_margeht",
            "vdl_isremiseen",
            "vdl_remisepourcentage",
            "vdl_remisevaleur"
          ]
        }
      );

    if (!actualisation.success || !actualisation.data) {
      throw new Error(
        "Remise enregistrée, mais relecture impossible."
      );
    }

    // 7. Actualiser uniquement la ligne concernée.
    const ligneActualisee = actualisation.data;

    setLignes(anciennes =>
      anciennes.map(ligne =>
        ligne.vdl_produitdevisid === ligneId
          ? ligneActualisee
          : ligne
      )
    );
  }


  return (
    <div className="app-shell">
      <header className="app-header">
        <div>
          <span className="app-eyebrow">POWER PLATFORM / CODE APP</span>
          <h1>Vincent Devis Manager</h1>
          <p>Gestion commerciale et suivi de rentabilité</p>
        </div>
        <span className="environment-badge">Développement</span>
      </header>

      {erreur && <div className="alert error">{erreur}</div>}

      <div className="workspace">
        <aside className="panel sidebar">
          <div className="panel-title">
            <h2>Devis</h2>
            <span className="counter">{devis.length}</span>
          </div>

          {loading && <p>Chargement des devis...</p>}

          {!loading && !erreur && devis.length === 0 && (
            <p className="empty-text">Aucun devis actif.</p>
          )}

          <div className="devis-list">
            {devis.map(d => (
              <button
                key={d.vdl_devisid}
                className={
                  "devis-card " +
                  (devisSelectionneId === d.vdl_devisid
                    ? "selected"
                    : "")
                }
                onClick={() => void selectionnerDevis(d.vdl_devisid)}
              >
                <span className="devis-card-title">
                  {d.vdl_identifiant}
                </span>
                <span className="devis-card-amount">
                  {formatMontant(d.vdl_prixvente)}
                </span>
                <span className="devis-card-caption">
                  Voir les détails et produits
                </span>
              </button>
            ))}
          </div>
        </aside>

        <main className="main-content">
          {!devisSelectionne ? (
            <section className="panel empty-state">
              <h2>Sélectionne un devis</h2>
              <p>
                Choisis un devis dans la liste pour consulter ses
                informations financières et ses produits.
              </p>
            </section>
          ) : (
            <>
              <section className="panel">
                <div className="section-heading">
                  <div>
                    <span className="section-overline">
                      DÉTAIL DU DEVIS
                    </span>
                    <h2>{devisSelectionne.vdl_identifiant}</h2>
                  </div>

                  <button
                    className="primary-button"
                    disabled={calculEnCours !== null}
                    onClick={() =>
                      void calculerRentabilite(
                        devisSelectionne.vdl_devisid
                      )
                    }
                  >
                    {calculEnCours === devisSelectionne.vdl_devisid
                      ? "Calcul en cours..."
                      : "Calculer la rentabilité"}
                  </button>
                </div>

                {message && (
                  <div
                    className={
                      "alert " +
                      (message.startsWith("Erreur")
                        ? "error"
                        : "success")
                    }
                    role="status"
                  >
                    {message}
                  </div>
                )}

                <div className="metrics">
                  <div className="metric-card">
                    <span>Prix de vente</span>
                    <strong>
                      {formatMontant(devisSelectionne.vdl_prixvente)}
                    </strong>
                  </div>

                  <div className="metric-card">
                    <span>Coût de revient</span>
                    <strong>
                      {formatMontant(devisSelectionne.vdl_coutrevient)}
                    </strong>
                  </div>

                  <div className="metric-card">
                    <span>Marge</span>
                    <strong>
                      {formatMontant(devisSelectionne.vdl_marge)}
                    </strong>
                  </div>

                  <div className="metric-card">
                    <span>Taux de rentabilité</span>
                    <strong>
                      {devisSelectionne.vdl_tauxrentabilite == null
                        ? "—"
                        : formatMontant(
                            devisSelectionne.vdl_tauxrentabilite
                          ) + " %"}
                    </strong>
                  </div>
                </div>
                <div className="financial-details">
                  <h3>Détail du chiffrage</h3>

                  <div className="financial-grid">
                    <FinancialField
                      label="Total HT avant remise globale"
                      value={devisSelectionne.vdl_prixhtavantremise}
                    />
                    <FinancialField
                      label="Total HT net"
                      value={devisSelectionne.vdl_prixhtnet}
                    />
                    <FinancialField
                      label="Taxe totale"
                      value={devisSelectionne.vdl_taxe}
                    />
                    <FinancialField
                      label="Total TTC"
                      value={devisSelectionne.vdl_prixttc}
                    />
                    <FinancialField
                      label="Coût de revient"
                      value={devisSelectionne.vdl_coutrevient}
                    />
                    <FinancialField
                      label="Marge HT"
                      value={devisSelectionne.vdl_marge}
                    />
                    <FinancialField
                      label="Taux de marque"
                      value={devisSelectionne.vdl_tauxmarquepourcentage}
                      suffix="%"
                    />
                    <FinancialField
                      label="Taux de marge"
                      value={devisSelectionne.vdl_tauxmargepourcentage}
                      suffix="%"
                    />
                  </div>
                </div>
                <div className="remise-section">
                  <RemiseEditor
                    key={devisSelectionne.vdl_devisid}
                    initial={{
                      isPourcentage:
                        devisSelectionne.vdl_isremiseen ?? false,

                      valeur: devisSelectionne.vdl_isremiseen
                        ? (devisSelectionne.vdl_remisepourcentage ?? 0)
                        : (devisSelectionne.vdl_remisevaleur ?? 0)
                    }}
                    onSave={(remise) =>
                      enregistrerRemise(
                        devisSelectionne.vdl_devisid,
                        remise
                      )
                    }
                  />
                </div>
              </section>
              <section className="panel">
                <div className="section-heading">
                  <div>
                    <span className="section-overline">
                      DÉTAIL COMMERCIAL
                    </span>
                    <h2>Lignes de devis</h2>
                  </div>
                  <span className="counter">
                    {lignes.length} ligne(s)
                  </span>
                </div>

                {chargementLignes && (
                  <p>Chargement des lignes...</p>
                )}

                {erreurLignes && (
                  <div className="alert error" role="alert">
                    {erreurLignes}
                  </div>
                )}

                {!chargementLignes &&
                  !erreurLignes &&
                  lignes.length === 0 && (
                    <p className="empty-text">
                      Aucun produit actif pour ce devis.
                    </p>
                  )}

                {!chargementLignes &&
                  !erreurLignes &&
                  lignes.length > 0 && (
                    <div className="table-scroll">
                      <table className="data-table">
                        <thead>
                          <tr>
                            <th>Référence</th>
                            <th className="numeric">Quantité</th>
                            <th className="numeric">Remise</th>
                            <th className="numeric">Total HT net</th>
                            <th>Actions</th>
                          </tr>
                        </thead>                                              
                        <tbody>
                          {lignes.map(ligne => (
                            <Fragment key={ligne.vdl_produitdevisid}>
                              {/* Ligne principale du produit */}
                              <tr>
                                <td>
                                  <strong>{ligne.vdl_identifiant}</strong>
                                </td>

                                <td className="numeric">
                                  {formatMontant(ligne.vdl_quantite)}
                                </td>

                                <td className="numeric">
                                  {ligne.vdl_isremiseen
                                    ? `${formatMontant(ligne.vdl_remisepourcentage)} %`
                                    : formatMontant(ligne.vdl_remisevaleur)}
                                </td>

                                <td className="numeric">
                                  {formatMontant(ligne.vdl_prixhtavecremise)}
                                </td>

                                <td>
                                  <button
                                    type="button"
                                    className="secondary-button"
                                    onClick={() =>
                                      setLigneEditionId(
                                        ligneEditionId === ligne.vdl_produitdevisid
                                          ? null
                                          : ligne.vdl_produitdevisid
                                      )
                                    }
                                  >
                                    {ligneEditionId === ligne.vdl_produitdevisid
                                      ? "Fermer"
                                      : "Modifier la remise"}
                                  </button>
                                </td>
                              </tr>

                              {/* Détail financier déjà développé */}
                              <tr className="line-details-row">
                                <td colSpan={5}>
                                  <details>
                                    <summary>Détail financier de la ligne</summary>

                                    <div className="financial-grid">
                                      <FinancialField
                                        label="Prix catalogue HT unitaire"
                                        value={ligne.vdl_prixbaseht}
                                      />
                                      <FinancialField
                                        label="Prix appliqué HT unitaire"
                                        value={ligne.vdl_prixbasehtaffecte}
                                      />
                                      <FinancialField
                                        label="Total catalogue HT"
                                        value={ligne.vdl_prixbaseglobalht}
                                      />
                                      <FinancialField
                                        label="Total appliqué HT"
                                        value={ligne.vdl_prixbaseglobalhtaffecte}
                                      />
                                      <FinancialField
                                        label="Écart en valeur"
                                        value={ligne.vdl_ecartenvaleur}
                                      />
                                      <FinancialField
                                        label="Écart"
                                        value={ligne.vdl_ecartpourcentage}
                                        suffix="%"
                                      />
                                      <FinancialField
                                        label="HT après remise"
                                        value={ligne.vdl_prixhtavecremise}
                                      />
                                      <FinancialField
                                        label="Taux de taxe"
                                        value={ligne.vdl_tauxtaxeapplique}
                                        suffix="%"
                                      />
                                      <FinancialField
                                        label="Taxe"
                                        value={ligne.vdl_taxe}
                                      />
                                      <FinancialField
                                        label="Prix TTC"
                                        value={ligne.vdl_prixttc}
                                      />
                                      <FinancialField
                                        label="Coût de revient unitaire"
                                        value={ligne.vdl_coutrevientunitaire}
                                      />
                                      <FinancialField
                                        label="Coût de revient total"
                                        value={ligne.vdl_coutrevienttotal}
                                      />
                                      <FinancialField
                                        label="Marge HT unitaire"
                                        value={ligne.vdl_margehtunitaire}
                                      />
                                      <FinancialField
                                        label="Marge HT totale"
                                        value={ligne.vdl_margeht}
                                      />
                                    </div>
                                  </details>
                                </td>
                              </tr>

                              {/* Éditeur de remise de la ligne */}
                              {ligneEditionId === ligne.vdl_produitdevisid && (
                                <tr className="editor-table-row">
                                  <td colSpan={5}>
                                    <RemiseEditor
                                      key={[
                                        ligne.vdl_produitdevisid,
                                        ligne.vdl_isremiseen,
                                        ligne.vdl_remisepourcentage,
                                        ligne.vdl_remisevaleur
                                      ].join(":")}
                                      initial={{
                                        isPourcentage: ligne.vdl_isremiseen ?? false,
                                        valeur: ligne.vdl_isremiseen
                                          ? (ligne.vdl_remisepourcentage ?? 0)
                                          : (ligne.vdl_remisevaleur ?? 0)
                                      }}
                                      onSave={async remise => {
                                        await enregistrerRemiseLigne(
                                          ligne.vdl_produitdevisid,
                                          remise
                                        );

                                        // Fermer l'éditeur après succès.
                                        setLigneEditionId(null);
                                      }}
                                    />
                                  </td>
                                </tr>
                              )}
                            </Fragment>
                          ))}
                        </tbody>
                      </table>
                    </div>
                  )}
              </section>
            </>
          )}
        </main>
      </div>
    </div>
  );
}

export default App;
