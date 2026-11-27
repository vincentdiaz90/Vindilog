if (typeof (vdl) === "undefined") {
    vdl = { __namespace: true };
}

if (typeof (vdl.Form) === "undefined") {
    vdl.Form = { __namespace: true };
}

vdl.Form.Opportunite = (function () {

    function onLoad(executionContext) {
        var formContext = executionContext.getFormContext();

        console.log("Opportunite OnLoad chargé");
    }

    return {
        OnLoad: onLoad
    };

})();