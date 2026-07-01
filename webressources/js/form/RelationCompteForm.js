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

    var lastModifiedOn = null;
    var formContext = null;

    function onLoad(executionContext) {
        formContext = executionContext.getFormContext();

        if (formContext.ui.getFormType() === 4) {
            return;
        }

        registerEvents(formContext);
        updateName(formContext);

        if (formContext.ui.getFormType() === 2) {
            Xrm.WebApi.retrieveRecord(
                formContext.data.entity.getEntityName(),
                formContext.data.entity.getId(),
                "?$select=modifiedon"
            ).then(onRetrieveModifiedOn);
        }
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
        var currentFormContext = executionContext.getFormContext();

        updateName(currentFormContext);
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

    function onSubgridLoad() {
        Xrm.WebApi.retrieveRecord(
            formContext.data.entity.getEntityName(),
            formContext.data.entity.getId(),
            "?$select=modifiedon"
        ).then(onRetrieveModifiedOn);
    }

    function onRetrieveModifiedOn(result) {
        if (lastModifiedOn != result.modifiedon) {
            var doRefresh = false;

            if (lastModifiedOn == null) {
                var subgrid =
                    formContext.getControl("Subgrid_ContactsAssocieCompte");

                if (subgrid) {
                    subgrid.addOnLoad(function () {
                        onSubgridLoad();
                    });
                }
            }
            else {
                doRefresh = true;
            }

            lastModifiedOn = result.modifiedon;

            if (doRefresh) {
                formContext.data.refresh(false);
            }
        }
    }

    function onSubgridChange(executionContext) {
        setTimeout(function () {
            if (!formContext) {
                return;
            }

            formContext.data.refresh(false);
        }, 1500);
    }

    function onSave(executionContext) {
        if (lastModifiedOn != -1) {
            lastModifiedOn = null;
        }
    }

    function setLastModifiedOn() {
        lastModifiedOn = -1;
    }

    return {
        OnLoad: onLoad,
        OnSave: onSave,
        SetLastModifiedOn: setLastModifiedOn,
        OnSubgridChange: onSubgridChange
    };

})();