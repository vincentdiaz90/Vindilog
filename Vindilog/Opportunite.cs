using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.ServiceModel;
using System.Text.RegularExpressions;
using Vindilog.Plugins.Common;

namespace Vindilog.Plugins
{
    public partial class Opportunite : BasePlugin
    {
        public Opportunite(String unsecureConfig, String secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Opportunite,
                PluginAction = ExecutePluginLogicCreatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Opportunite,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Opportunite,
                PluginAction = ExecutePluginLogicUpdatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Opportunite,
                PluginAction = ExecutePluginLogicUpdatePostOp
            });
        }

        public void ExecutePluginLogicCreatePreOp(IServiceProvider serviceProvider)
        {
            // Logique avant création
        }

        public void ExecutePluginLogicCreatePostOp(IServiceProvider serviceProvider)
        {
            // Logique après création
        }

        public void ExecutePluginLogicUpdatePreOp(IServiceProvider serviceProvider)
        {
            var localContext = new LocalPluginContext<Entity>(serviceProvider);

            ITracingService tracingService =
                (ITracingService)serviceProvider.GetService(typeof(ITracingService));

            tracingService.Trace("=== START ExecutePluginLogicUpdatePreOp ===");

            tracingService.Trace(
                "Context - MessageName: {0}, Depth: {1}, UserId: {2}, InitiatingUserId: {3}",
                localContext.PluginExecutionContext.MessageName,
                localContext.Depth,
                localContext.PluginExecutionContext.UserId,
                localContext.PluginExecutionContext.InitiatingUserId
            );

            if (localContext.Depth > 1)
            {
                tracingService.Trace("STOP - Depth > 1.");
                return;
            }

            Entity Opportunite = localContext.TargetEntity;

            if (Opportunite == null)
            {
                tracingService.Trace("STOP - TargetEntity is null.");
                return;
            }

            tracingService.Trace(
                "Target retrieved - LogicalName: {0}, Id: {1}",
                Opportunite.LogicalName,
                Opportunite.Id
            );

            if (localContext.PluginExecutionContext.MessageName != MessageNames.Update)
            {
                tracingService.Trace(
                    "STOP - MessageName is not Update. Current value: {0}",
                    localContext.PluginExecutionContext.MessageName
                );

                return;
            }

            if (!localContext.PluginExecutionContext.PreEntityImages.Contains("Image"))
            {
                tracingService.Trace("STOP - PreImage 'Image' not found.");
                return;
            }

            Entity OpportuniteImage =
                localContext.PluginExecutionContext.PreEntityImages["Image"];

            tracingService.Trace(
                "PreImage retrieved - LogicalName: {0}, Id: {1}",
                OpportuniteImage.LogicalName,
                OpportuniteImage.Id
            );

            OptionSetValue stateCodeOpportunite =
                Opportunite.GetAttributeValue<OptionSetValue>("statecode");

            OptionSetValue stateCodeOpportuniteImage =
                OpportuniteImage.GetAttributeValue<OptionSetValue>("statecode");

            if (stateCodeOpportunite == null)
            {
                tracingService.Trace(
                    "STOP - statecode is not present in Target. No state transition to evaluate."
                );

                return;
            }

            tracingService.Trace(
                "Target statecode: {0}",
                stateCodeOpportunite.Value
            );

            if (stateCodeOpportuniteImage == null)
            {
                tracingService.Trace(
                    "STOP - statecode is not present in PreImage."
                );

                return;
            }

            tracingService.Trace(
                "PreImage statecode: {0}",
                stateCodeOpportuniteImage.Value
            );

            tracingService.Trace(
                "State transition detected: {0} -> {1}",
                stateCodeOpportuniteImage.Value,
                stateCodeOpportunite.Value
            );

            // On contrôle uniquement la réactivation :
            // Inactive (1) -> Active (0)
            if (stateCodeOpportuniteImage.Value == 1
                && stateCodeOpportunite.Value == 0)
            {
                tracingService.Trace(
                    "Sensitive transition detected: opportunity reactivation (1 -> 0)."
                );

                Guid userId =
                    localContext.PluginExecutionContext.UserId;

                tracingService.Trace(
                    "Executing user Dataverse ID: {0}",
                    userId
                );

                Entity user = localContext.OrganizationService.Retrieve(
                    "systemuser",
                    userId,
                    new ColumnSet("azureactivedirectoryobjectid", "fullname")
                );

                tracingService.Trace(
                    "SystemUser retrieved - Id: {0}, FullName: {1}",
                    user.Id,
                    user.GetAttributeValue<String>("fullname")
                );

                Guid entraObjectId =
                    user.GetAttributeValue<Guid>(
                        "azureactivedirectoryobjectid"
                    );

                tracingService.Trace(
                    "Microsoft Entra Object ID: {0}",
                    entraObjectId
                );

                if (entraObjectId == Guid.Empty)
                {
                    tracingService.Trace(
                        "ERROR - azureactivedirectoryobjectid is empty."
                    );

                    throw new InvalidPluginExecutionException(
                        "Impossible d'identifier l'utilisateur Microsoft Entra."
                    );
                }

                RetrieveAadUserRolesRequest request =
                    new RetrieveAadUserRolesRequest()
                    {
                        DirectoryObjectId = entraObjectId,
                        ColumnSet = new ColumnSet("name")
                    };

                tracingService.Trace(
                    "Calling RetrieveAadUserRoles for DirectoryObjectId: {0}",
                    entraObjectId
                );

                RetrieveAadUserRolesResponse response =
                    (RetrieveAadUserRolesResponse)
                    localContext.OrganizationService.Execute(request);

                EntityCollection roles =
                    response.EntityCollection;

                tracingService.Trace(
                    "RetrieveAadUserRoles returned {0} role(s).",
                    roles != null ? roles.Entities.Count : 0
                );

                String rolesAutorisesValue =
                    GetEnvironmentVariableValue(
                        localContext.OrganizationService,
                        "vdl_roleSecurite"
                    );

                if (String.IsNullOrWhiteSpace(rolesAutorisesValue))
                {
                    throw new InvalidPluginExecutionException(
                        "Aucun rôle autorisé à réactiver une opportunité n'est configuré."
                    );
                }

                String[] rolesAutorises =
                    rolesAutorisesValue
                        .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(r => r.Trim())
                        .ToArray();

                bool utilisateurAutorise = false;

                if (roles != null)
                {
                    foreach (Entity role in roles.Entities)
                    {
                        String roleName =
                            role.GetAttributeValue<String>("name");

                        tracingService.Trace(
                            "Effective role found: {0}",
                            roleName ?? "<null>"
                        );

                        if (String.IsNullOrWhiteSpace(roleName))
                            continue;

                        if (rolesAutorises.Contains(
                            roleName,
                            StringComparer.OrdinalIgnoreCase))
                        {
                            tracingService.Trace(
                                "AUTHORIZED ROLE MATCH: {0}",
                                roleName
                            );

                            utilisateurAutorise = true;
                            break;
                        }
                    }
                }

                tracingService.Trace(
                    "Authorization result: {0}",
                    utilisateurAutorise
                );

                if (!utilisateurAutorise)
                {
                    tracingService.Trace(
                        "BLOCKED - User is not authorized to reactivate this opportunity."
                    );

                    throw new InvalidPluginExecutionException(
                        "Vous n'êtes pas autorisé à réactiver une opportunité terminée."
                    );
                }

                tracingService.Trace(
                    "AUTHORIZED - Opportunity reactivation is allowed."
                );
            }
            else
            {
                tracingService.Trace(
                    "Transition is not 1 -> 0. No special authorization required."
                );
            }

            tracingService.Trace("=== END ExecutePluginLogicUpdatePreOp ===");
        }
        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {
            // Logique après modification
        }

        private String GetEnvironmentVariableValue( IOrganizationService service, String schemaName)
        {
            QueryExpression query = new QueryExpression("environmentvariabledefinition");
            query.ColumnSet = new ColumnSet("defaultvalue");

            query.Criteria.AddCondition(
                "schemaname",
                ConditionOperator.Equal,
                schemaName
            );

            LinkEntity valueLink = query.AddLink(
                "environmentvariablevalue",
                "environmentvariabledefinitionid",
                "environmentvariabledefinitionid",
                JoinOperator.LeftOuter
            );

            valueLink.Columns = new ColumnSet("value");
            valueLink.EntityAlias = "currentvalue";

            EntityCollection results = service.RetrieveMultiple(query);

            if (results.Entities.Count == 0) return null;

            Entity definition = results.Entities.First();

            if (definition.Attributes.Contains("currentvalue.value"))
            {
                AliasedValue currentValue = definition.GetAttributeValue<AliasedValue>("currentvalue.value");

                if (currentValue?.Value != null)
                    return currentValue.Value.ToString();
            }

            return definition.GetAttributeValue<String>("defaultvalue");
        }
    }
}