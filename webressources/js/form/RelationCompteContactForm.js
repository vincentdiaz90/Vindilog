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

vdl.Form.RelationCompteContact = (function () {

    function onLoad(executionContext) {
        var formContext = executionContext.getFormContext();

        registerEvents(formContext);
        updateFields(formContext);
    }

    function registerEvents(formContext) {
        var relationCompteAttr = formContext.getAttribute("vdl_relationcompteid");
        var contactAttr = formContext.getAttribute("vdl_contactid");

        if (relationCompteAttr) {
            relationCompteAttr.addOnChange(onFieldChange);
        }

        if (contactAttr) {
            contactAttr.addOnChange(onFieldChange);
        }
    }

    function onFieldChange(executionContext) {
        var formContext = executionContext.getFormContext();

        updateFields(formContext);
    }

    async function updateFields(formContext) {
        var relationCompteAttr = formContext.getAttribute("vdl_relationcompteid");
        var contactAttr = formContext.getAttribute("vdl_contactid");
        var compteLieAttr = formContext.getAttribute("vdl_comptelieid");
        var typeRoleAttr = formContext.getAttribute("vdl_typerolecode");
        var nomAttr = formContext.getAttribute("vdl_nom");

        if (!relationCompteAttr || !compteLieAttr || !typeRoleAttr || !nomAttr) {
            return;
        }

        var relationCompteValue = relationCompteAttr.getValue();
        var contactValue = contactAttr ? contactAttr.getValue() : null;

        if (!relationCompteValue || relationCompteValue.length === 0) {
            clearAutoFields(compteLieAttr, typeRoleAttr, nomAttr);
            return;
        }

        var relationCompteId = relationCompteValue[0].id.replace(/[{}]/g, "");

        try {
            var relationCompte = await Xrm.WebApi.retrieveRecord(
                "vdl_relationcompte",
                relationCompteId,
                "?$select=_vdl_comptelieid_value,vdl_typerolecode,vdl_nom"
            );

            if (relationCompte._vdl_comptelieid_value) {
                compteLieAttr.setValue([{
                    id: relationCompte._vdl_comptelieid_value,
                    name: relationCompte["_vdl_comptelieid_value@OData.Community.Display.V1.FormattedValue"],
                    entityType: "vdl_compte"
                }]);
                compteLieAttr.setSubmitMode("always");
            }

            if (relationCompte.vdl_typerolecode !== null && relationCompte.vdl_typerolecode !== undefined) {
                typeRoleAttr.setValue(relationCompte.vdl_typerolecode);
                typeRoleAttr.setSubmitMode("always");
            }

            updateName(nomAttr, contactValue, relationCompte);
        }
        catch (error) {
            console.error("Erreur récupération relation compte :", error.message);
        }
    }

    function updateName(nomAttr, contactValue, relationCompte) {
        var contactName = null;
        var relationName = relationCompte.vdl_nom;

        if (contactValue && contactValue.length > 0) {
            contactName = contactValue[0].name;
        }

        if (!contactName || !relationName) {
            return;
        }

        nomAttr.setValue(contactName + " - " + relationName);
        nomAttr.setSubmitMode("always");
    }

    function clearAutoFields(compteLieAttr, typeRoleAttr, nomAttr) {
        compteLieAttr.setValue(null);
        compteLieAttr.setSubmitMode("always");

        typeRoleAttr.setValue(null);
        typeRoleAttr.setSubmitMode("always");

        nomAttr.setValue(null);
        nomAttr.setSubmitMode("always");
    }

    return {
        OnLoad: onLoad
    };

})();