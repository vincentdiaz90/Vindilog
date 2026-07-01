if (typeof (vdl) === "undefined") {
    var vdl = { __namespace: true };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = { __namespace: true };
}

vdl.Form.ProduitOpportunite = (function () {

    function onLoad(executionContext) {
        var formContext = executionContext.getFormContext();

        registerEvents(formContext);
    }

    function registerEvents(formContext) {
        var produitAttr = formContext.getAttribute("vdl_produitid");
        var quantiteAttr = formContext.getAttribute("vdl_quantite");
        var remisePourcentageAttr = formContext.getAttribute("vdl_remisepourcentage");
        var remiseValeurAttr = formContext.getAttribute("vdl_remisevaleur");
        var typeRemiseAttr = formContext.getAttribute("vdl_typeremise");

        if (produitAttr) {
            produitAttr.addOnChange(onProduitChange);
        }

        if (quantiteAttr) {
            quantiteAttr.addOnChange(onMontantChange);
        }

        if (remisePourcentageAttr) {
            remisePourcentageAttr.addOnChange(onMontantChange);
        }

        if (remiseValeurAttr) {
            remiseValeurAttr.addOnChange(onMontantChange);
        }

        if (typeRemiseAttr) {
            typeRemiseAttr.addOnChange(onMontantChange);
        }
    }

    async function onProduitChange(executionContext) {
        var formContext = executionContext.getFormContext();

        await setTarificationFromProduit(formContext);
        calculateAmounts(formContext);
    }

    function onMontantChange(executionContext) {
        var formContext = executionContext.getFormContext();

        calculateAmounts(formContext);
    }

    async function setTarificationFromProduit(formContext) {
        var produitAttr = formContext.getAttribute("vdl_produitid");
        var opportuniteAttr = formContext.getAttribute("vdl_opportuniteid");

        if (!produitAttr || !opportuniteAttr) {
            return;
        }

        var produitValue = produitAttr.getValue();
        var opportuniteValue = opportuniteAttr.getValue();

        if (!produitValue || produitValue.length === 0 ||
            !opportuniteValue || opportuniteValue.length === 0) {
            return;
        }

        var produitId = cleanGuid(produitValue[0].id);
        var opportuniteId = cleanGuid(opportuniteValue[0].id);

        var opportunite = await Xrm.WebApi.retrieveRecord(
            "vdl_opportunite",
            opportuniteId,
            "?$select=_vdl_compteid_value,vdl_relationcommerciale"
        );

        var relationCommerciale = opportunite.vdl_relationcommerciale;

        var query =
            "?$select=vdl_listeprixid,vdl_nom,vdl_montantht,vdl_tauxtva,_transactioncurrencyid_value" +
            "&$filter=" +
            "_vdl_produitid_value eq " + produitId +
            " and statecode eq 0" +
            " and vdl_isactif eq true";

        if (relationCommerciale !== null && relationCommerciale !== undefined) {
            query += " and vdl_typeclient eq " + relationCommerciale;
        }

        var result = await Xrm.WebApi.retrieveMultipleRecords(
            "vdl_listeprix",
            query
        );

        if (!result.entities || result.entities.length === 0) {
            console.warn("Aucune tarification trouvée pour ce produit.");
            return;
        }

        var tarif = result.entities[0];

        setLookupValue(
            formContext,
            "vdl_tarificationid",
            tarif.vdl_listeprixid,
            tarif.vdl_nom,
            "vdl_listeprix"
        );

        setMoneyValue(formContext, "vdl_prixunitaireht", tarif.vdl_montantht);

        setOptionValue(formContext, "vdl_tauxtva", tarif.vdl_tauxtva);

        if (tarif._transactioncurrencyid_value) {
            setLookupValue(
                formContext,
                "transactioncurrencyid",
                tarif._transactioncurrencyid_value,
                tarif["_transactioncurrencyid_value@OData.Community.Display.V1.FormattedValue"],
                "transactioncurrency"
            );
        }

        var descriptionAttr = formContext.getAttribute("vdl_description");
        if (descriptionAttr && !descriptionAttr.getValue()) {
            descriptionAttr.setValue(produitValue[0].name);
            descriptionAttr.setSubmitMode("always");
        }
    }

    function calculateAmounts(formContext) {
        var prixUnitaire = getNumber(formContext, "vdl_prixunitaireht");
        var quantite = getNumber(formContext, "vdl_quantite");
        var tauxTva = getNumber(formContext, "vdl_tauxtva");

        if (!quantite || quantite <= 0) {
            quantite = 1;
            setNumberValue(formContext, "vdl_quantite", quantite);
        }

        var montantHTAvantRemise = prixUnitaire * quantite;

        var typeRemise = getBoolean(formContext, "vdl_typeremise");
        var remisePourcentage = getNumber(formContext, "vdl_remisepourcentage");
        var remiseValeur = getNumber(formContext, "vdl_remisevaleur");

        var montantRemise = 0;

        if (typeRemise === true) {
            montantRemise = montantHTAvantRemise * remisePourcentage / 100;
            setMoneyValue(formContext, "vdl_remisevaleur", montantRemise);
        }
        else {
            montantRemise = remiseValeur;
            if (montantHTAvantRemise > 0) {
                setNumberValue(
                    formContext,
                    "vdl_remisepourcentage",
                    montantRemise / montantHTAvantRemise * 100
                );
            }
        }

        var montantHT = montantHTAvantRemise - montantRemise;

        if (montantHT < 0) {
            montantHT = 0;
        }

        var montantTVA = montantHT * tauxTva / 100;
        var montantTTC = montantHT + montantTVA;

        setMoneyValue(formContext, "vdl_montantht", montantHT);
        setMoneyValue(formContext, "vdl_montanttva", montantTVA);
        setMoneyValue(formContext, "vdl_montantttc", montantTTC);
    }

    function cleanGuid(id) {
        return id.replace(/[{}]/g, "");
    }

    function getNumber(formContext, fieldName) {
        var attr = formContext.getAttribute(fieldName);
        var value = attr ? attr.getValue() : null;

        return value ? Number(value) : 0;
    }

    function getBoolean(formContext, fieldName) {
        var attr = formContext.getAttribute(fieldName);

        return attr ? attr.getValue() : false;
    }

    function setMoneyValue(formContext, fieldName, value) {
        setNumberValue(formContext, fieldName, value);
    }

    function setNumberValue(formContext, fieldName, value) {
        var attr = formContext.getAttribute(fieldName);

        if (attr) {
            attr.setValue(value);
            attr.setSubmitMode("always");
        }
    }

    function setOptionValue(formContext, fieldName, value) {
        var attr = formContext.getAttribute(fieldName);

        if (attr && value !== null && value !== undefined) {
            attr.setValue(value);
            attr.setSubmitMode("always");
        }
    }

    function setLookupValue(formContext, fieldName, id, name, entityType) {
        var attr = formContext.getAttribute(fieldName);

        if (attr) {
            attr.setValue([{
                id: id,
                name: name,
                entityType: entityType
            }]);

            attr.setSubmitMode("always");
        }
    }

    return {
        OnLoad: onLoad
    };

})();