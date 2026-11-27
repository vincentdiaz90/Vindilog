if (typeof (vdl) === "undefined") {
    var vdl = {
        __namespace: true
    };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = {
        __namespace: true
    };
}

vdl.Form.RelationCompte = (function () {

    function onLoad(executionContext) {

        var formContext = executionContext.getFormContext();

        registerEvents(formContext);

        updateName(formContext);
    }

    function registerEvents(formContext) {

        var compteLieAttr =
            formContext.getAttribute("vdl_comptelieid");

        var typeRoleAttr =
            formContext.getAttribute("vdl_typerolecode");

        if (compteLieAttr) {
            compteLieAttr.addOnChange(onFieldChange);
        }

        if (typeRoleAttr) {
            typeRoleAttr.addOnChange(onFieldChange);
        }
    }

    function onFieldChange(executionContext) {

        var formContext = executionContext.getFormContext();

        updateName(formContext);
    }

    async function updateName(formContext) {

        var compteLieAttr =
            formContext.getAttribute("vdl_comptelieid");

        var typeRoleAttr =
            formContext.getAttribute("vdl_typerolecode");

        var nomAttr =
            formContext.getAttribute("vdl_nom");

        if (!compteLieAttr || !typeRoleAttr || !nomAttr) {
            return;
        }

        var compteLieValue = compteLieAttr.getValue();
        var typeRoleText = typeRoleAttr.getText();

        if (!compteLieValue ||
            compteLieValue.length === 0 ||
            !typeRoleText) {
            return;
        }

        var compteId =
            compteLieValue[0].id.replace(/[{}]/g, "");

        try {

            var compte = await Xrm.WebApi.retrieveRecord(
                "vdl_compte",
                compteId,
                "?$select=vdl_nom"
            );

            var nomCompte = compte.vdl_nom;

            if (!nomCompte) {
                return;
            }

            var generatedName =
                nomCompte + " - " + typeRoleText;

            nomAttr.setValue(generatedName);

            nomAttr.setSubmitMode("always");
        }
        catch (error) {

            console.error(
                "Erreur récupération compte lié :",
                error.message
            );
        }
    }

    return {
        OnLoad: onLoad
    };

})();