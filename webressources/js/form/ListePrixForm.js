if (typeof (vdl) === "undefined") {
    var vdl = { __namespace: true };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = { __namespace: true };
}

vdl.Form.ListePrix = (function () {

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
        var formContext = executionContext.getFormContext();

        storeNatureOptions(formContext);
        registerEvents(formContext);
        toggleFields(formContext);
    }

    function registerEvents(formContext) {
        var relationAttr = formContext.getAttribute("vdl_relationcode");

        if (relationAttr) {
            relationAttr.addOnChange(onRelationChange);
        }
    }

    function onRelationChange(executionContext) {
        var formContext = executionContext.getFormContext();

        clearNatureRelation(formContext);
        toggleFields(formContext);
    }

    function toggleFields(formContext) {
        var relationAttr = formContext.getAttribute("vdl_relationcode");

        if (!relationAttr) {
            return;
        }

        var relationValue = relationAttr.getValue();

        updateNatureRelationVisibility(formContext, relationValue);
    }

    function updateNatureRelationVisibility(formContext, relationValue) {
        var natureAttr = formContext.getAttribute("vdl_naturerelationcode");
        var natureCtrl = formContext.getControl("vdl_naturerelationcode");

        if (!natureAttr || !natureCtrl) {
            return;
        }

        if (relationValue === null || relationValue === undefined) {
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

    return {
        OnLoad: onLoad
    };

})();