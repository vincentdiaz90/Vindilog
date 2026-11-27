using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class ProduitOpportunite : BasePlugin
    {
        public ProduitOpportunite(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = CreatePreOperation
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = UpdatePreOperation
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = UpdateParentTotals
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = UpdateParentTotals
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Delete,
                EntityName = EntityNames.ProduitOpportunite,
                PluginAction = UpdateParentTotals
            });
        }

        private void CreatePreOperation(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);
            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            Entity target = Commun.GetTarget(context);
            if (target == null || target.LogicalName != EntityNames.ProduitOpportunite)
                return;

            EntityReference produitRef = target.GetAttributeValue<EntityReference>("vdl_produitid");
            EntityReference opportuniteRef = target.GetAttributeValue<EntityReference>("vdl_opportuniteid");

            if (produitRef == null)
                throw new InvalidPluginExecutionException("Le produit est obligatoire.");

            if (opportuniteRef == null)
                throw new InvalidPluginExecutionException("L'opportunité est obligatoire.");

            Entity opportunite = service.Retrieve(
                opportuniteRef.LogicalName,
                opportuniteRef.Id,
                new ColumnSet(
                    "vdl_relationcode",
                    "vdl_naturerelationcode",
                    "transactioncurrencyid"
                )
            );

            Entity listePrix = Commun.GetListePrix(service, produitRef, opportunite);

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
            if (target == null || target.LogicalName != EntityNames.ProduitOpportunite)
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
                parentLogicalName: EntityNames.Opportunite,
                childLogicalName: EntityNames.ProduitOpportunite,
                parentLookupName: "vdl_opportuniteid"
            );
        }
    }
}