using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Text.RegularExpressions;
//using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class RelationCompte : BasePlugin
    {
        public RelationCompte(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.RelationCompte,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.RelationCompte,
                PluginAction = ExecutePluginLogicUpdatePostOp
            });

        }

        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider)
        {
            //
        }


        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {

            UpdateDataCompteContacts(serviceProvider);
            

        }

        public void VerifyContactPrincipalUnique(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);

            if (localContext.Depth > 1) return;

            var context = localContext.PluginExecutionContext;
            var service = localContext.OrganizationService;
            var tracing = localContext.TracingService;

            if (!context.InputParameters.Contains("Target") || !(context.InputParameters["Target"] is Entity target)) return;
 

            if (target.LogicalName != "vdl_relationcompte") return;

            Boolean isPrincipal = target.GetAttributeValue<Boolean>("vdl_isprincipal");

            if (!isPrincipal) return;

            Entity relation = target;

            if (context.MessageName == "Update")
            {
                relation = service.Retrieve(
                    target.LogicalName,
                    target.Id,
                    new ColumnSet("vdl_compteid", "vdl_contactrole", "vdl_isprincipal")
                );
            }

            var compteRef = relation.GetAttributeValue<EntityReference>("vdl_compteid");
            var roleRef = relation.GetAttributeValue<EntityReference>("vdl_contactrole");

            if (compteRef == null || roleRef == null)
                return;

            var query = new QueryExpression("vdl_relationcompte")
            {
                ColumnSet = new ColumnSet("vdl_isprincipal")
            };

            query.Criteria.AddCondition("vdl_compteid", ConditionOperator.Equal, compteRef.Id);
            query.Criteria.AddCondition("vdl_contactrole", ConditionOperator.Equal, roleRef.Id);
            query.Criteria.AddCondition("vdl_isprincipal", ConditionOperator.Equal, true);
            query.Criteria.AddCondition("vdl_relationcompteid", ConditionOperator.NotEqual, target.Id);

            var others = service.RetrieveMultiple(query);

            foreach (var other in others.Entities)
            {
                var update = new Entity("vdl_relationcompte", other.Id);
                update["vdl_isprincipal"] = false;

                service.Update(update);
            }

        }

        public void UpdateDataCompteContacts(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);

            if (localContext.Depth > 1) return;

            Entity RelationCompte = null;
            Entity PreviousRelationCompte = null;

            if (localContext.PluginExecutionContext.PreEntityImages.Contains("Image"))
            {
                PreviousRelationCompte = localContext.PluginExecutionContext.PreEntityImages["Image"];
            }
            if (localContext.PluginExecutionContext.PostEntityImages.Contains("Image"))
            {
                RelationCompte = localContext.PluginExecutionContext.PostEntityImages["Image"];
            }
            else
            {
                RelationCompte = localContext.TargetEntity;
            }

            if (RelationCompte == null || PreviousRelationCompte == null) return;

            OptionSetValue previousTypeRole = PreviousRelationCompte.GetAttributeValue<OptionSetValue>("vdl_typerolecode");

            OptionSetValue newTypeRole = RelationCompte.GetAttributeValue<OptionSetValue>("vdl_typerolecode");

            if (previousTypeRole == null || newTypeRole == null) return;
            if (previousTypeRole.Value == newTypeRole.Value) return;

            Guid relationCompteId = localContext.PluginExecutionContext.PrimaryEntityId;

            QueryExpression qRelationCompteContact = new QueryExpression("vdl_relationcomptecontact")
            {
                ColumnSet = new ColumnSet("vdl_typerolecode")
            };

            qRelationCompteContact.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
            qRelationCompteContact.Criteria.AddCondition("vdl_relationcompteid", ConditionOperator.Equal, relationCompteId);

            EntityCollection collRelationCompteContact =
                localContext.OrganizationService.RetrieveMultiple(qRelationCompteContact);

            foreach (Entity relationCompteContact in collRelationCompteContact.Entities)
            {
                OptionSetValue currentTypeRole =
                    relationCompteContact.GetAttributeValue<OptionSetValue>("vdl_typerolecode");

                if (currentTypeRole != null && currentTypeRole.Value == newTypeRole.Value)
                {
                    continue;
                }

                Entity updateRelationCompteContact =
                    new Entity("vdl_relationcomptecontact", relationCompteContact.Id);

                updateRelationCompteContact["vdl_typerolecode"] =
                    new OptionSetValue(newTypeRole.Value);

                localContext.OrganizationService.Update(updateRelationCompteContact);
            }
        }

    }
}