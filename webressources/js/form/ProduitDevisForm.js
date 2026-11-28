
// JavaScript source code

if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = { __namespace: true };
}

vdl.Form.ProduitDevis = (function () {

    var versionSelection = 0;

    var correspondances = {
        vdl_coutrevient: "vdl_coutrevientunitaire",
        vdl_prixhtunitaire: "vdl_prixbaseht"
    };

    function onLoad(executionContext) {
        var formContext = executionContext.getFormContext();

        registerEvents(formContext);
        updateFields(formContext);
    }

    function registerEvents(formContext) {
        var produitAttr = formContext.getAttribute("vdl_produitid");

        if (produitAttr) {
            produitAttr.addOnChange(onProduitChange);
        }
    }

    function updateFields(formContext) {
        var champsLectureSeule = [
            "vdl_coutrevientunitaire",
            "vdl_prixbaseht"
        ];

        champsLectureSeule.forEach(function (nom) {
            var controle = formContext.getControl(nom);

            if (controle) {
                controle.setDisabled(true);
            }
        });
    }

    function effacerPrix(formContext) {
        Object.keys(correspondances).forEach(function (source) {
            var destination = correspondances[source];
            var attribut = formContext.getAttribute(destination);

            if (attribut) {
                attribut.setValue(null);
                attribut.setSubmitMode("always");
            }
        });
    }

    async function onProduitChange(executionContext) {
        var formContext = executionContext.getFormContext();
        var version = ++versionSelection;

        formContext.ui.clearFormNotification(
            "erreurInitialisationProduit"
        );

        var selection = formContext
            .getAttribute("vdl_produitid")
            ?.getValue();

        if (!selection || selection.length === 0) {
            effacerPrix(formContext);
            return;
        }

        var produitId = selection[0].id.replace(/[{}]/g, "");

        effacerPrix(formContext);

        try {
            await vdl.Commun.InitialisationProduit.Appliquer(
                formContext,
                produitId,
                correspondances,
                function () {
                    var selectionActuelle = formContext
                        .getAttribute("vdl_produitid")
                        ?.getValue();

                    return version === versionSelection &&
                        selectionActuelle?.[0]?.id
                            .replace(/[{}]/g, "")
                            .toLowerCase() ===
                        produitId.toLowerCase();
                }
            );
        } catch (error) {
            if (version !== versionSelection) {
                return;
            }

            effacerPrix(formContext);

            formContext.ui.setFormNotification(
                error.message ||
                "Impossible d'initialiser le produit.",
                "ERROR",
                "erreurInitialisationProduit"
            );
        }
    }

    return {
        OnLoad: onLoad
    };

})();
