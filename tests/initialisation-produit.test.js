const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const root = path.resolve(__dirname, '..');

(async () => {
    for (const helper of ['InitialisationProduit.js', 'webressources/js/Commun/InitialisationProduit.js']) {
        const attrs = new Map();
        function attr(name, value) {
            const a = { value, getValue() { return this.value; }, setValue(v) { this.value = v; },
                setSubmitMode(mode) { this.mode = mode; }, addOnChange(fn) { this.change = fn; } };
            attrs.set(name, a); return a;
        }
        attr('vdl_produitid', [{ id: '{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}' }]);
        attr('vdl_coutrevientunitaire', null); attr('vdl_prixbaseht', null);
        const notices = [];
        const form = { getAttribute: name => attrs.get(name), getControl: () => null,
            ui: { clearFormNotification() {}, setFormNotification(message) { notices.push(message); } } };
        const ctx = vm.createContext({ console, Xrm: { WebApi: { async retrieveRecord(table, id, query) {
            assert.equal(table, 'vdl_produit');
            assert.equal(id, 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa');
            assert.ok(['?$select=vdl_coutrevient,vdl_prixhtunitaire', '?$select=vdl_prixhtunitaire'].includes(query));
            return { vdl_coutrevient: 150, vdl_prixhtunitaire: 200 };
        } } } });
        vm.runInContext(fs.readFileSync(path.join(root, helper), 'utf8'), ctx);
        vm.runInContext(fs.readFileSync(path.join(root, 'webressources/js/form/ProduitDevisForm.js'), 'utf8'), ctx);
        assert.equal(ctx.vdl.Commun.InitialisationProduit.Appliquer, ctx.vdl.Commun.InitialisationProduit.Onload);
        const execution = { getFormContext: () => form };
        ctx.vdl.Form.ProduitDevis.OnLoad(execution);
        await attrs.get('vdl_produitid').change(execution);
        assert.deepEqual(notices, []);
        assert.equal(attrs.get('vdl_coutrevientunitaire').value, 150);
        assert.equal(attrs.get('vdl_prixbaseht').value, 200);
        assert.equal(attrs.get('vdl_prixbaseht').mode, 'always');
        attrs.get('vdl_prixbaseht').value = 123;
        await ctx.vdl.Commun.InitialisationProduit.Appliquer(form,
            'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', { vdl_prixhtunitaire: 'vdl_prixbaseht' }, () => false)
            .catch(e => { throw e; });
        assert.equal(attrs.get('vdl_prixbaseht').value, 123, 'réponse obsolète ignorée');
        console.log('OK initialisation UX avec ' + helper);
    }
})().catch(error => { console.error(error); process.exitCode = 1; });
