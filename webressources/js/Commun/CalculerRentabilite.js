// JavaScript source code

if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Commun) === "undefined") {
    vdl.Commun = { __namespace: true };
}

vdl.Commun.CalculerRentabilite = async function (executionContext) {
    try {
        // Récupération du contexte du formulaire
        var formContext = executionContext.getFormContext();

        // Vérification de l'enregistrement
        var devisId = formContext.data.entity.getId();

        if (!devisId) {
            await Xrm.Navigation.openAlertDialog({
                text: "Veuillez enregistrer le devis avant de calculer sa rentabilité."
            });
            return;
        }

        // Suppression des accolades du GUID
        devisId = devisId.replace(/[{}]/g, "");

        // Construction de la requête
        var request = {
            DevisId: devisId,

            getMetadata: function () {
                return {
                    boundParameter: null,
                    parameterTypes: {
                        DevisId: {
                            typeName: "Edm.Guid",
                            structuralProperty: 1
                        }
                    },
                    operationType: 0,
                    operationName: "vdl_CalculerRentabilite"
                };
            }
        };

        // Appel de la Custom API
        var response = await Xrm.WebApi.online.execute(request);

        if (!response.ok) {
            throw new Error(
                "Erreur HTTP : " + response.status
            );
        }

        // Lecture des résultats
        var result = await response.json();

        console.log("Marge :", result.Marge);
        console.log(
            "Taux de rentabilité :",
            result.TauxRentabilite
        );

        // Affichage dans Dynamics 365
        await Xrm.Navigation.openAlertDialog({
            title: "Résultat du calcul",
            text:
                "Marge : " + result.Marge + " €\n" +
                "Taux de rentabilité : " +
                result.TauxRentabilite + " %"
        });

    } catch (error) {
        console.error(
            "Erreur Custom API :",
            error
        );

        await Xrm.Navigation.openErrorDialog({
            message: error.message
        });
    }
};
