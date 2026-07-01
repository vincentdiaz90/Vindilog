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

vdl.Form.Opportunite = (function () {

    var lastModifiedOn = null;
    var formContext = null;

    var ROLE = {
        FOURNISSEUR: 948300000,
        CLIENT: 948300001,
        PARTENAIRE: 948300002,
        FILIALE: 948300003
    };

    var NATURE_RELATION = {
        NOUVEAU_CLIENT: 948300000,
        CLIENT_STANDARD: 948300001,
        CLIENT_REGULIER: 948300002,
        VIP: 948300003,
        GRAND_COMPTE: 948300004,

        NOUVEAU_PARTENAIRE: 948300005,
        PARTENAIRE_STANDARD: 948300006,
        PARTENAIRE_REGULIER: 948300007,
        PARTENAIRE_STRATEGIQUE: 948300008,

        NOUVEAU_FOURNISSEUR: 948300009,
        FOURNISSEUR_STANDARD: 948300010,
        FOURNISSEUR_REGULIER: 948300011,
        FOURNISSEUR_STRATEGIQUE: 948300012,

        FILIALE_INTERNE: 948300013,
        FILIALE_EXTERNE: 948300014
    };

    var natureOptions = [];

    function onLoad(executionContext) {
        formContext = executionContext.getFormContext();

        if (formContext.ui.getFormType() === 4) {
            return;
        }

        storeNatureOptions(formContext);
        registerEvents(formContext);
        toggleFields(formContext);

        if (formContext.ui.getFormType() === 2) {
            Xrm.WebApi.retrieveRecord(
                formContext.data.entity.getEntityName(),
                formContext.data.entity.getId(),
                "?$select=modifiedon"
            ).then(onRetrieveModifiedOn);
        }
    }

    function registerEvents(formContext) {
        var compteAttr = formContext.getAttribute("vdl_compteid");
        var relationAttr = formContext.getAttribute("vdl_relationcode");
        var natureRelationAttr = formContext.getAttribute("vdl_naturerelationcode");

        if (compteAttr) {
            compteAttr.addOnChange(onFieldChange);
        }

        if (relationAttr) {
            relationAttr.addOnChange(onRelationChange);
        }

        if (natureRelationAttr) {
            natureRelationAttr.addOnChange(onFieldChange);
        }
    }

    function onFieldChange(executionContext) {
        var currentFormContext = executionContext.getFormContext();

        toggleFields(currentFormContext);
    }

    function onRelationChange(executionContext) {
        var currentFormContext = executionContext.getFormContext();

        clearNatureRelation(currentFormContext);
        toggleFields(currentFormContext);
    }

    function toggleFields(formContext) {
        var compteAttr = formContext.getAttribute("vdl_compteid");
        var relationAttr = formContext.getAttribute("vdl_relationcode");
        var natureRelationAttr = formContext.getAttribute("vdl_naturerelationcode");

        if (!compteAttr || !relationAttr || !natureRelationAttr) {
            return;
        }

        var hasCompte = compteAttr.getValue() !== null;
        var relationValue = relationAttr.getValue();
        var hasRelation = relationValue !== null && relationValue !== undefined;
        var hasNatureRelation = natureRelationAttr.getValue() !== null;

        setControlVisible(formContext, "vdl_relationcode", hasCompte);

        updateNatureRelationVisibility(formContext, hasCompte, relationValue);

        setControlVisible(
            formContext,
            "vdl_contactprincipalid",
            hasCompte && hasRelation && hasNatureRelation
        );
    }

    function updateNatureRelationVisibility(formContext, hasCompte, relationValue) {
        var natureAttr = formContext.getAttribute("vdl_naturerelationcode");
        var natureCtrl = formContext.getControl("vdl_naturerelationcode");

        if (!natureAttr || !natureCtrl) {
            return;
        }

        if (!hasCompte || relationValue === null || relationValue === undefined) {
            natureCtrl.setVisible(false);
            natureAttr.setRequiredLevel("none");
            natureAttr.setValue(null);
            natureAttr.setSubmitMode("always");
            return;
        }

        var allowedValues = getAllowedNatureValues(relationValue);

        if (!allowedValues || allowedValues.length === 0) {
            natureCtrl.setVisible(false);
            natureAttr.setRequiredLevel("none");
            natureAttr.setValue(null);
            natureAttr.setSubmitMode("always");
            return;
        }

        natureCtrl.setVisible(true);
        natureAttr.setRequiredLevel("required");

        filterNatureOptions(formContext, allowedValues);
    }

    function storeNatureOptions(formContext) {
        var natureCtrl = formContext.getControl("vdl_naturerelationcode");

        if (!natureCtrl) {
            return;
        }

        natureOptions = natureCtrl.getOptions();
    }

    function filterNatureOptions(formContext, allowedValues) {
        var natureCtrl = formContext.getControl("vdl_naturerelationcode");

        if (!natureCtrl) {
            return;
        }

        natureCtrl.clearOptions();

        natureOptions.forEach(function (option) {
            if (allowedValues.indexOf(option.value) !== -1) {
                natureCtrl.addOption(option);
            }
        });
    }

    function getAllowedNatureValues(relationValue) {
        switch (relationValue) {
            case ROLE.CLIENT:
                return [
                    NATURE_RELATION.NOUVEAU_CLIENT,
                    NATURE_RELATION.CLIENT_STANDARD,
                    NATURE_RELATION.CLIENT_REGULIER,
                    NATURE_RELATION.VIP,
                    NATURE_RELATION.GRAND_COMPTE
                ];

            case ROLE.PARTENAIRE:
                return [
                    NATURE_RELATION.NOUVEAU_PARTENAIRE,
                    NATURE_RELATION.PARTENAIRE_STANDARD,
                    NATURE_RELATION.PARTENAIRE_REGULIER,
                    NATURE_RELATION.PARTENAIRE_STRATEGIQUE
                ];

            case ROLE.FOURNISSEUR:
                return [
                    NATURE_RELATION.NOUVEAU_FOURNISSEUR,
                    NATURE_RELATION.FOURNISSEUR_STANDARD,
                    NATURE_RELATION.FOURNISSEUR_REGULIER,
                    NATURE_RELATION.FOURNISSEUR_STRATEGIQUE
                ];

            case ROLE.FILIALE:
                return [
                    NATURE_RELATION.FILIALE_INTERNE,
                    NATURE_RELATION.FILIALE_EXTERNE
                ];

            default:
                return [];
        }
    }

    function clearNatureRelation(formContext) {
        var natureAttr = formContext.getAttribute("vdl_naturerelationcode");

        if (natureAttr) {
            natureAttr.setValue(null);
            natureAttr.setSubmitMode("always");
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
                    formContext.getControl("Subgrid_ProduitsOpportunite");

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

    function setControlVisible(formContext, controlName, visible) {
        var control = formContext.getControl(controlName);

        if (control) {
            control.setVisible(visible);
        }
    }

    return {
        OnLoad: onLoad,
        OnSave: onSave,
        SetLastModifiedOn: setLastModifiedOn,
        OnSubgridChange: onSubgridChange
    };

})();