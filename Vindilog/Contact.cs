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
    public partial class Contact : BasePlugin
    {
        public Contact(string unsecureConfig, string secureConfig)
            : base(unsecureConfig, secureConfig)
        {
            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Contact,
                PluginAction = ExecutePluginLogicCreatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Create,
                EntityName = EntityNames.Contact,
                PluginAction = ExecutePluginLogicCreatePostOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PreOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Contact,
                PluginAction = ExecutePluginLogicUpdatePreOp
            });

            base.RegisteredEvents.Add(new PluginEvent()
            {
                Stage = eStage.PostOperation,
                MessageName = MessageNames.Update,
                EntityName = EntityNames.Contact,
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
            // Logique avant modification
        }

        public void ExecutePluginLogicUpdatePostOp(IServiceProvider serviceProvider)
        {
            // Logique après modification
        }
    }
}