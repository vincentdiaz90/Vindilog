
if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Ribbon) === "undefined") {
    vdl.Ribbon = { __namespace: true };
}

vdl.Ribbon.Devis = (function () {

    async function calculerRentabilite(primaryControl) {
        try {
            var formContext = primaryControl;

            // Vérifier si le formulaire contient des modifications
            // non enregistrées
            if (formContext.data.entity.getIsDirty()) {
                await Xrm.Navigation.openAlertDialog({
                    text: "Veuillez enregistrer le devis avant de calculer sa rentabilité."
                });
                return;
            }

            // Récupération du GUID du devis
            var devisId = formContext.data.entity.getId();

            if (!devisId) {
                await Xrm.Navigation.openAlertDialog({
                    text: "Veuillez enregistrer le devis avant de calculer sa rentabilité."
                });
                return;
            }

            devisId = devisId.replace(/[{}]/g, "");

            // URL de la Custom API
            var url =
                Xrm.Utility.getGlobalContext().getClientUrl() +
                "/api/data/v9.2/vdl_CalculerRentabilite";

            // Appel de la Custom API
            var response = await fetch(url, {
                method: "POST",
                headers: {
                    "Accept": "application/json",
                    "Content-Type": "application/json; charset=utf-8",
                    "OData-Version": "4.0",
                    "OData-MaxVersion": "4.0"
                },
                body: JSON.stringify({
                    DevisId: devisId
                })
            });

            if (!response.ok) {
                var errorText = await response.text();
                throw new Error(errorText);
            }

            // Le plugin C# a terminé son traitement
            // et enregistré les résultats dans Dataverse

            // Actualisation des données du formulaire
            await formContext.data.refresh(false);

            console.log("Rentabilité calculée et formulaire actualisé.");

        } catch (error) {
            console.error("Erreur Custom API :", error);

            await Xrm.Navigation.openErrorDialog({
                message: error.message
            });
        }
    }

    return {
        CalculerRentabilite: calculerRentabilite
    };

})();
