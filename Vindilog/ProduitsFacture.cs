using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class ProduitFacture : BasePlugin
    {
        public ProduitFacture(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitFacture,
                PluginAction = CreatePreOperation
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitFacture,
                PluginAction = UpdatePreOperation
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitFacture,
                PluginAction = UpdateParentTotals
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitFacture,
                PluginAction = UpdateParentTotals
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Delete,
                EntityName = EntityNames.ProduitFacture,
                PluginAction = UpdateParentTotals
            });
        }

        private void CreatePreOperation(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            Entity target = Commun.GetTarget(context);
            if (target == null || target.LogicalName != EntityNames.ProduitFacture)
                return;

            EntityReference produitRef = target.GetAttributeValue<EntityReference>("vdl_produitid");
            EntityReference factureRef = target.GetAttributeValue<EntityReference>("vdl_factureid");

            if (produitRef == null)
                throw new InvalidPluginExecutionException("Le produit est obligatoire.");

            if (factureRef == null)
                throw new InvalidPluginExecutionException("L'opportunité est obligatoire.");

            Entity facture = service.Retrieve(
                factureRef.LogicalName,
                factureRef.Id,
                new ColumnSet(
                    "vdl_relationcode",
                    "vdl_naturerelationcode",
                    "transactioncurrencyid"
                )
            );

            Entity listePrix = Commun.GetListePrix(service, produitRef, facture);

            Commun.AppliquerListePrix(target, listePrix);

            Commun.GenererNomProduit(
                service,
                target,
                produitRef,
                listePrix
            );

            Commun.CalculerMontantsLigne(
                target,
                preImage: null,
                avecRemise: false
            );
        }

        private void UpdatePreOperation(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            Entity target = Commun.GetTarget(context);
            if (target == null || target.LogicalName != EntityNames.ProduitFacture)
                return;

            if (target.Contains("vdl_produitid"))
            {
                throw new InvalidPluginExecutionException(
                    "Le produit ne peut pas être modifié après la création de la ligne."
                );
            }

            Entity preImage = Commun.GetPreImage(context);

            if (preImage == null)
            {
                preImage = service.Retrieve(
                    target.LogicalName,
                    target.Id,
                    new ColumnSet(
                        "vdl_prixunitaireht",
                        "vdl_quantite",
                        "vdl_tauxtvacode"
                    )
                );
            }

            Commun.CalculerMontantsLigne(
                target,
                preImage,
                avecRemise: false
            );
        }

        private void UpdateParentTotals(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);

            Commun.CalculerTotauxParent(
                service: localContext.OrganizationService,
                context: localContext.PluginExecutionContext,
                parentLogicalName: EntityNames.Facture,
                childLogicalName: EntityNames.ProduitFacture,
                parentLookupName: "vdl_factureid"
            );
        }
    }
}