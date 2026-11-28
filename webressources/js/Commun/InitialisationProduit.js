
// JavaScript source code

if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Commun) === "undefined") {
    vdl.Commun = { __namespace: true };
}

vdl.Commun.InitialisationProduit = (function () {

    async function onload(
        formContext,
        produitId,
        correspondances,
        estSelectionValide
    ) {
        if (!produitId) {
            throw new Error(
                "Aucun produit sélectionné."
            );
        }

        var champs = Object.keys(correspondances);

        if (champs.length === 0) {
            return;
        }

        // Récupérer les informations du produit.
        var produit = await Xrm.WebApi.retrieveRecord(
            "vdl_produit",
            produitId,
            "?$select=" + champs.join(",")
        );

        // Vérifier que l'utilisateur n'a pas changé
        // de produit pendant la récupération.
        if (estSelectionValide &&
            !estSelectionValide()) {
            return;
        }

        // Vérifier les valeurs avant toute affectation.
        champs.forEach(function (source) {
            if (produit[source] == null) {
                throw new Error(
                    "Le champ " + source +
                    " n'est pas renseigné sur le produit."
                );
            }
        });

        // Copier les champs du produit vers la ligne.
        champs.forEach(function (source) {

            var destination = correspondances[source];

            var attribut = formContext.getAttribute(
                destination
            );

            if (!attribut) {
                throw new Error(
                    "Champ de destination introuvable : " +
                    destination
                );
            }

            attribut.setValue(produit[source]);
            attribut.setSubmitMode("always");
        });
    }

    return {
        Onload: onload,
        Appliquer: onload
    };

})();
