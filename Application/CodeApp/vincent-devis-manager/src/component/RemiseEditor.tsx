
import { useState } from "react";

export type Remise = {
  isPourcentage: boolean;
  valeur: number;
};

type RemiseEditorProps = {
  initial: Remise;
  onSave: (remise: Remise) => Promise<void>;
};

export function RemiseEditor({
  initial,
  onSave
}: RemiseEditorProps) {
  const [isPourcentage, setIsPourcentage] =
    useState(initial.isPourcentage);

  const [valeur, setValeur] =
    useState(String(initial.valeur));

  const [saving, setSaving] = useState(false);
  const [erreur, setErreur] = useState<string | null>(null);
  const [succes, setSucces] = useState(false);

  const montant = Number(valeur);

  const valide =
    valeur.trim() !== "" &&
    Number.isFinite(montant) &&
    montant >= 0 &&
    (!isPourcentage || montant <= 100);

  const modifie =
    isPourcentage !== initial.isPourcentage ||
    montant !== initial.valeur;

  async function enregistrer() {
    if (!valide || !modifie || saving) return;

    setSaving(true);
    setErreur(null);
    setSucces(false);

    try {
      await onSave({
        isPourcentage,
        valeur: montant
      });

      setSucces(true);
    } catch (error) {
      setErreur(
        error instanceof Error ? error.message : String(error)
      );
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="remise-editor">
      <h3>Remise commerciale</h3>

      <div className="remise-fields">
        <label>
          Type de remise
          <select
            value={isPourcentage ? "1" : "0"}
            disabled={saving}
            onChange={e => {
              setIsPourcentage(e.target.value === "1");
              setSucces(false);
            }}
          >
            <option value="0">Montant fixe</option>
            <option value="1">Pourcentage</option>
          </select>
        </label>

        <label>
          {isPourcentage ? "Remise (%)" : "Remise (devise du devis)"}
          <input
            type="number"
            min="0"
            max={isPourcentage ? 100 : undefined}
            step="any"
            value={valeur}
            disabled={saving}
            onChange={e => {
              setValeur(e.target.value);
              setSucces(false);
            }}
          />
        </label>
      </div>

      {!valide && (
        <p className="field-error">
          Saisis une valeur positive valide.
          {isPourcentage && " Maximum : 100 %."}
        </p>
      )}

      {erreur && <p className="field-error" role="alert">{erreur}</p>}
      {succes && <p className="field-success">Remise enregistrée.</p>}

      <button
        type="button"
        className="primary-button"
        disabled={!valide || !modifie || saving}
        onClick={() => void enregistrer()}
      >
        {saving ? "Enregistrement..." : "Enregistrer la remise"}
      </button>
    </div>
  );
}
