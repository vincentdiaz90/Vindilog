
// JavaScript source code

// =========================================================
// INITIALISATION DES NAMESPACES
// =========================================================

if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = { __namespace: true };
}

vdl.Form.ProduitDevisForm = (function () {

    // Identifiants des notifications.
    var notificationModification = "modificationsNonEnregistrees";
    var notificationErreurProduit = "erreurProduit";
    var notificationErreurTaxe = "erreurTaxe";
    var notificationErreurCalcul = "erreurCalcul";


    // =========================================================
    // 1. INITIALISATION DU FORMULAIRE
    // =========================================================

    function onload(executionContext) {
        var formContext = executionContext.getFormContext();

        // Enregistrer les événements propres aux calculs.
        var produitAttr = formContext.getAttribute("vdl_produitid");
        var quantiteAttr = formContext.getAttribute("vdl_quantite");

        var modeRemiseAttr = formContext.getAttribute("vdl_isremiseen");
        var remisePctAttr = formContext.getAttribute("vdl_remisepourcentage");
        var remiseValeurAttr = formContext.getAttribute("vdl_remisevaleur");

        var codeTaxeAttr = formContext.getAttribute("vdl_codetaxeid");

        if (produitAttr) {
            produitAttr.addOnChange(onProduitChange);
        }

        if (quantiteAttr) {
            quantiteAttr.addOnChange(onCalculChange);
        }

        if (modeRemiseAttr) {
            modeRemiseAttr.addOnChange(onCalculChange);
        }

        if (remisePctAttr) {
            remisePctAttr.addOnChange(onCalculChange);
        }

        if (remiseValeurAttr) {
            remiseValeurAttr.addOnChange(onCalculChange);
        }

        if (codeTaxeAttr) {
            codeTaxeAttr.addOnChange(onCodeTaxeChange);
        }

        // Verrouiller les champs calculés.
        var champsLectureSeule = [
            "vdl_coutrevientunitaire",
            "vdl_prixbaseht",
            "vdl_coutrevienttotal",
            "vdl_prixbaseglobalht",
            "vdl_prixbasehtaffecte",
            "vdl_prixbaseglobalhtaffecte",
            "vdl_margehtunitaire",
            "vdl_margeht",
            "vdl_tauxtaxeapplique",
            "vdl_taxe",
            "vdl_prixttc"
        ];

        champsLectureSeule.forEach(function (nomChamp) {
            var controle = formContext.getControl(nomChamp);

            if (controle) {
                controle.setDisabled(true);
            }
        });

        // Adapter le champ de remise modifiable.
        updateRemiseFields(formContext);

        // Surveiller l'ensemble des attributs du formulaire.
        formContext.data.entity.attributes.forEach(function (attribut) {
            attribut.addOnChange(onFormChange);
        });

        // Surveiller les enregistrements.
        formContext.data.entity.addOnPostSave(onPostSave);

        // Vérifier l'état initial du formulaire.
        updateNotification(formContext);

        // Ne pas recalculer à l'ouverture :
        // on conserve les valeurs historiques enregistrées.
    }


    // =========================================================
    // 2. FONCTIONS DE LECTURE ET D'ÉCRITURE
    // =========================================================

    function lireValeur(formContext, nomChamp) {
        var attribut = formContext.getAttribute(nomChamp);

        return attribut ? attribut.getValue() : null;
    }


    function ecrireValeur(formContext, nomChamp, valeur) {
        var attribut = formContext.getAttribute(nomChamp);

        if (!attribut) {
            console.warn("Champ absent du formulaire :", nomChamp);
            return;
        }

        // Éviter les affectations inutiles.
        if (attribut.getValue() !== valeur) {
            attribut.setValue(valeur);
        }

        // Transmettre aussi les champs désactivés.
        attribut.setSubmitMode("always");
    }


    function arrondirMontant(valeur) {
        // Arrondi à deux décimales, symétrique
        // pour les valeurs positives et négatives.
        var signe = valeur < 0 ? -1 : 1;

        return signe * Math.round(
            (Math.abs(valeur) + Number.EPSILON) * 100
        ) / 100;
    }


    function recupererIdLookup(formContext, nomChamp) {
        var selection = lireValeur(formContext, nomChamp);

        if (!selection || selection.length === 0) {
            return null;
        }

        return selection[0].id.replace(/[{}]/g, "").toLowerCase();
    }


    // =========================================================
    // 3. MODIFICATION DU PRODUIT
    // =========================================================

    async function onProduitChange(executionContext) {
        var formContext = executionContext.getFormContext();

        formContext.ui.clearFormNotification(
            notificationErreurProduit
        );

        var produitId = recupererIdLookup(
            formContext,
            "vdl_produitid"
        );

        // Effacer les anciens prix unitaires.
        ecrireValeur(
            formContext,
            "vdl_coutrevientunitaire",
            null
        );

        ecrireValeur(
            formContext,
            "vdl_prixbaseht",
            null
        );

        // Recalculer pour effacer les anciens résultats.
        recalculerLigne(formContext);

        // Aucun produit sélectionné.
        if (!produitId) {
            return;
        }

        try {
            // Récupérer les informations du nouveau produit.
            var produit = await Xrm.WebApi.retrieveRecord(
                "vdl_produit",
                produitId,
                "?$select=vdl_coutrevient,vdl_prixhtunitaire"
            );

            // Ignorer une réponse concernant un ancien produit.
            var produitActuelId = recupererIdLookup(
                formContext,
                "vdl_produitid"
            );

            if (produitActuelId !== produitId) {
                return;
            }

            // Vérifier les deux prix unitaires.
            if (produit.vdl_coutrevient == null ||
                produit.vdl_prixhtunitaire == null) {
                throw new Error(
                    "Le coût de revient ou le prix HT est manquant."
                );
            }

            // Affecter les nouvelles valeurs.
            ecrireValeur(
                formContext,
                "vdl_coutrevientunitaire",
                produit.vdl_coutrevient
            );

            ecrireValeur(
                formContext,
                "vdl_prixbaseht",
                produit.vdl_prixhtunitaire
            );

            // Recalculer toute la ligne.
            recalculerLigne(formContext);

        } catch (error) {

            // Ne pas afficher une erreur d'une ancienne sélection.
            if (recupererIdLookup(formContext, "vdl_produitid")
                !== produitId) {
                return;
            }

            console.error("Erreur produit :", error);

            formContext.ui.setFormNotification(
                "Impossible de récupérer le produit : " +
                error.message,
                "ERROR",
                notificationErreurProduit
            );
        }
    }


    // =========================================================
    // 4. MODIFICATION DU CODE TAXE
    // =========================================================

    async function onCodeTaxeChange(executionContext) {
        var formContext = executionContext.getFormContext();

        formContext.ui.clearFormNotification(
            notificationErreurTaxe
        );

        var codeTaxeId = recupererIdLookup(
            formContext,
            "vdl_codetaxeid"
        );

        // Effacer immédiatement l'ancien taux.
        ecrireValeur(
            formContext,
            "vdl_tauxtaxeapplique",
            null
        );

        // Réinitialiser les montants de taxe et le TTC.
        calculerTaxeEtTTC(formContext);

        // Aucun code taxe sélectionné.
        if (!codeTaxeId) {
            updateNotification(formContext);
            return;
        }

        try {
            // Lire le taux dans la table Code taxe.
            var codeTaxe = await Xrm.WebApi.retrieveRecord(
                "vdl_codetaxe",
                codeTaxeId,
                "?$select=vdl_montant"
            );

            // Ignorer une réponse concernant un ancien code taxe.
            var codeTaxeActuelId = recupererIdLookup(
                formContext,
                "vdl_codetaxeid"
            );

            if (codeTaxeActuelId !== codeTaxeId) {
                return;
            }

            if (codeTaxe.vdl_montant == null) {
                throw new Error(
                    "Le code taxe ne possède pas de taux."
                );
            }

            // Copier le taux du référentiel vers la ligne.
            ecrireValeur(
                formContext,
                "vdl_tauxtaxeapplique",
                codeTaxe.vdl_montant
            );

            // Recalculer le montant de taxe et le TTC.
            calculerTaxeEtTTC(formContext);
            updateNotification(formContext);

        } catch (error) {

            if (recupererIdLookup(formContext, "vdl_codetaxeid")
                !== codeTaxeId) {
                return;
            }

            console.error("Erreur code taxe :", error);

            formContext.ui.setFormNotification(
                "Impossible de récupérer le taux de taxe : " +
                error.message,
                "ERROR",
                notificationErreurTaxe
            );
        }
    }


    // =========================================================
    // 5. MODIFICATION DE LA QUANTITÉ OU DE LA REMISE
    // =========================================================

    function onCalculChange(executionContext) {
        var formContext = executionContext.getFormContext();

        updateRemiseFields(formContext);
        recalculerLigne(formContext);
    }


    // =========================================================
    // 6. CHAMPS DE REMISE MODIFIABLES
    // =========================================================

    function updateRemiseFields(formContext) {
        var isPourcentage = lireValeur(
            formContext,
            "vdl_isremiseen"
        ) === true;

        var pourcentageControl = formContext.getControl(
            "vdl_remisepourcentage"
        );

        var valeurControl = formContext.getControl(
            "vdl_remisevaleur"
        );

        // Le commercial ne peut modifier que le mode choisi.
        if (pourcentageControl) {
            pourcentageControl.setDisabled(!isPourcentage);
        }

        if (valeurControl) {
            valeurControl.setDisabled(isPourcentage);
        }
    }


    // =========================================================
    // 7. CALCUL GLOBAL DE LA LIGNE
    // =========================================================

    function recalculerLigne(formContext) {

        formContext.ui.clearFormNotification(
            notificationErreurCalcul
        );

        // 1. Récupérer les valeurs de base.
        var quantite = lireValeur(formContext, "vdl_quantite");

        var coutUnitaire = lireValeur(
            formContext,
            "vdl_coutrevientunitaire"
        );

        var prixCatalogueUnitaire = lireValeur(
            formContext,
            "vdl_prixbaseht"
        );

        var isPourcentage = lireValeur(
            formContext,
            "vdl_isremiseen"
        ) === true;

        // 2. Quantité ou prix manquant.
        if (quantite == null || quantite <= 0 ||
            coutUnitaire == null ||
            prixCatalogueUnitaire == null) {

            effacerMontantsCalcules(formContext);

            // Conserver la remise saisie par le commercial,
            // mais effacer sa représentation calculée.
            if (isPourcentage) {
                ecrireValeur(formContext, "vdl_remisevaleur", null);
            } else {
                ecrireValeur(formContext, "vdl_remisepourcentage", null);
            }

            updateNotification(formContext);
            return;
        }

        // 3. Calculer les montants de base.
        var coutTotal = arrondirMontant(
            coutUnitaire * quantite
        );

        var prixCatalogueTotal = arrondirMontant(
            prixCatalogueUnitaire * quantite
        );

        ecrireValeur(
            formContext,
            "vdl_coutrevienttotal",
            coutTotal
        );

        ecrireValeur(
            formContext,
            "vdl_prixbaseglobalht",
            prixCatalogueTotal
        );

        // 4. Récupérer la remise saisie.
        var champRemise = isPourcentage
            ? "vdl_remisepourcentage"
            : "vdl_remisevaleur";

        var remiseSaisie = lireValeur(
            formContext,
            champRemise
        );

        // Absence de remise = aucune réduction.
        var remiseValeur = 0;

        if (remiseSaisie == null) {

            // Effacer la représentation calculée.
            if (isPourcentage) {
                ecrireValeur(formContext, "vdl_remisevaleur", null);
            } else {
                ecrireValeur(formContext, "vdl_remisepourcentage", null);
            }

        } else {

            // 5. Vérifier les règles de remise.
            if (isPourcentage) {

                if (remiseSaisie < 0 || remiseSaisie > 100) {
                    afficherErreurCalcul(
                        formContext,
                        "La remise doit être comprise entre 0 et 100 %."
                    );
                    effacerMontantsApresRemise(formContext);
                    updateNotification(formContext);
                    return;
                }

                remiseValeur = arrondirMontant(
                    prixCatalogueTotal * remiseSaisie / 100
                );

                // Mettre à jour la remise en valeur.
                ecrireValeur(
                    formContext,
                    "vdl_remisevaleur",
                    remiseValeur
                );

            } else {

                if (remiseSaisie < 0 ||
                    remiseSaisie > prixCatalogueTotal) {

                    afficherErreurCalcul(
                        formContext,
                        "La remise en valeur dépasse le total catalogue HT."
                    );

                    effacerMontantsApresRemise(formContext);
                    updateNotification(formContext);
                    return;
                }

                remiseValeur = remiseSaisie;

                var remisePourcentage = prixCatalogueTotal === 0
                    ? 0
                    : arrondirMontant(
                        remiseValeur / prixCatalogueTotal * 100
                    );

                // Mettre à jour la remise en pourcentage.
                ecrireValeur(
                    formContext,
                    "vdl_remisepourcentage",
                    remisePourcentage
                );
            }
        }

        // 6. Calculer les prix appliqués après remise.
        var totalAppliqueHT = arrondirMontant(
            prixCatalogueTotal - remiseValeur
        );

        var prixAppliqueUnitaire = arrondirMontant(
            totalAppliqueHT / quantite
        );

        ecrireValeur(
            formContext,
            "vdl_prixbasehtaffecte",
            prixAppliqueUnitaire
        );

        ecrireValeur(
            formContext,
            "vdl_prixbaseglobalhtaffecte",
            totalAppliqueHT
        );

        // 7. Calculer les marges.
        var margeUnitaire = arrondirMontant(
            prixAppliqueUnitaire - coutUnitaire
        );

        var margeTotale = arrondirMontant(
            totalAppliqueHT - coutTotal
        );

        ecrireValeur(
            formContext,
            "vdl_margehtunitaire",
            margeUnitaire
        );

        ecrireValeur(
            formContext,
            "vdl_margeht",
            margeTotale
        );

        // 8. Calculer la taxe et le TTC.
        calculerTaxeEtTTC(formContext);

        // 9. Actualiser le bandeau.
        updateNotification(formContext);
    }


    // =========================================================
    // 8. CALCUL DE LA TAXE ET DU TTC
    // =========================================================

    function calculerTaxeEtTTC(formContext) {

        var codeTaxeId = recupererIdLookup(
            formContext,
            "vdl_codetaxeid"
        );

        var tauxTaxe = lireValeur(
            formContext,
            "vdl_tauxtaxeapplique"
        );

        var totalAppliqueHT = lireValeur(
            formContext,
            "vdl_prixbaseglobalhtaffecte"
        );

        // Aucune taxe possible sans code, taux ou total HT.
        if (!codeTaxeId || tauxTaxe == null ||
            totalAppliqueHT == null) {

            ecrireValeur(formContext, "vdl_taxe", null);
            ecrireValeur(formContext, "vdl_prixttc", null);
            return;
        }

        if (tauxTaxe < 0) {
            ecrireValeur(formContext, "vdl_taxe", null);
            ecrireValeur(formContext, "vdl_prixttc", null);

            afficherErreurCalcul(
                formContext,
                "Le taux de taxe ne peut pas être négatif."
            );
            return;
        }

        // Calculer le montant de taxe.
        var montantTaxe = arrondirMontant(
            totalAppliqueHT * tauxTaxe / 100
        );

        // Calculer le prix TTC.
        var prixTTC = arrondirMontant(
            totalAppliqueHT + montantTaxe
        );

        ecrireValeur(
            formContext,
            "vdl_taxe",
            montantTaxe
        );

        ecrireValeur(
            formContext,
            "vdl_prixttc",
            prixTTC
        );
    }


    // =========================================================
    // 9. RÉINITIALISATION DES CHAMPS CALCULÉS
    // =========================================================

    function effacerMontantsCalcules(formContext) {

        // Montants dépendant de la quantité.
        ecrireValeur(formContext, "vdl_coutrevienttotal", null);
        ecrireValeur(formContext, "vdl_prixbaseglobalht", null);

        effacerMontantsApresRemise(formContext);
    }


    function effacerMontantsApresRemise(formContext) {

        // Prix appliqués.
        ecrireValeur(formContext, "vdl_prixbasehtaffecte", null);
        ecrireValeur(formContext, "vdl_prixbaseglobalhtaffecte", null);

        // Marges.
        ecrireValeur(formContext, "vdl_margehtunitaire", null);
        ecrireValeur(formContext, "vdl_margeht", null);

        // Montants de taxe et TTC.
        ecrireValeur(formContext, "vdl_taxe", null);
        ecrireValeur(formContext, "vdl_prixttc", null);
    }


    // =========================================================
    // 10. NOTIFICATIONS
    // =========================================================

    function afficherErreurCalcul(formContext, message) {
        formContext.ui.setFormNotification(
            message,
            "ERROR",
            notificationErreurCalcul
        );
    }


    function onFormChange(executionContext) {
        var formContext = executionContext.getFormContext();

        updateNotification(formContext);
    }


    function updateNotification(formContext) {

        var isDirty = formContext.data.entity.getIsDirty();

        if (isDirty) {

            formContext.ui.setFormNotification(
                "Des modifications ne sont pas encore enregistrées. " +
                "Enregistrez pour valider les données dans Dataverse.",
                "WARNING",
                notificationModification
            );

        } else {

            formContext.ui.clearFormNotification(
                notificationModification
            );
        }
    }


    // =========================================================
    // 11. APRÈS UN ENREGISTREMENT
    // =========================================================

    function onPostSave(executionContext) {

        var formContext = executionContext.getFormContext();
        var eventArgs = executionContext.getEventArgs();

        // Ne rien confirmer si l'enregistrement échoue.
        if (!eventArgs.getIsSaveSuccess()) {
            return;
        }

        // Mettre à jour le bandeau.
        updateNotification(formContext);

        // Les valeurs définitives restent celles du C#.
        // Pas de refresh automatique afin de ne pas écraser
        // une éventuelle modification en cours.
    }


    // =========================================================
    // 12. FONCTION PUBLIQUE
    // =========================================================

    return {
        Onload: onload
    };

})();
