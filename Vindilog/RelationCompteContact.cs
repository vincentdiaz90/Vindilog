using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
//using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class RelationCompteContact : BasePlugin
    {
        public RelationCompteContact(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.RelationCompteContact,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.RelationCompteContact,
                PluginAction = ExecutePluginLogicUpdatePostOp
            });
        }

        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider)
        {
            VerifyContactPrincipalUnique(serviceProvider);
        }

        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {
            VerifyContactPrincipalUnique(serviceProvider);
        }

        public void VerifyContactPrincipalUnique(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);

            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;

            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (target.LogicalName != EntityNames.RelationCompteContact)
                return;

            if (!target.Contains("vdl_iscontactprincipal"))
                return;

            bool isPrincipal =
                target.GetAttributeValue<bool>("vdl_iscontactprincipal");

            if (!isPrincipal)
                return;

            if (localContext.Depth > 3)
                return;

            Entity relationCompteContact = target;

            if (context.MessageName == MessageNames.Update)
            {
                relationCompteContact = service.Retrieve(
                    target.LogicalName,
                    target.Id,
                    new ColumnSet("vdl_relationcompteid", "vdl_iscontactprincipal")
                );
            }

            var relationCompteRef =
                relationCompteContact.GetAttributeValue<EntityReference>("vdl_relationcompteid");

            if (relationCompteRef == null)
                return;

            var query = new QueryExpression(EntityNames.RelationCompteContact)
            {
                ColumnSet = new ColumnSet("vdl_iscontactprincipal")
            };

            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            query.Criteria.AddCondition("vdl_relationcompteid", ConditionOperator.Equal, relationCompteRef.Id);
            query.Criteria.AddCondition("vdl_iscontactprincipal", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_relationcomptecontactid", ConditionOperator.NotEqual, target.Id);

            var others = service.RetrieveMultiple(query);

            foreach (var other in others.Entities)
            {
                var update = new Entity(EntityNames.RelationCompteContact, other.Id);
                update["vdl_iscontactprincipal"] = false;

                service.Update(update);
            }

            UpdateParentRelationCompte(service, relationCompteRef.Id);
        }

        private void UpdateParentRelationCompte(IOrganizationService service, Guid relationCompteId)
        {
            var updateParent = new Entity(EntityNames.RelationCompte, relationCompteId);

            updateParent["vdl_lastcontactprincipalupdate"] = DateTime.UtcNow;

            service.Update(updateParent);
        }
    }
}