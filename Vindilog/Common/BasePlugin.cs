using System;
using System.Collections.ObjectModel;
using System.Linq;
using Microsoft.Xrm.Sdk;

namespace Vindilog.Plugins.Common
{
    public abstract class BasePlugin : IPlugin
    {
        protected Collection<PluginEvent> RegisteredEvents { get; private set; }

        protected string UnsecureConfig { get; private set; }

        protected string SecureConfig { get; private set; }

        protected BasePlugin(string unsecureConfig, string secureConfig)
        {
            UnsecureConfig = unsecureConfig;
            SecureConfig = secureConfig;
            RegisteredEvents = new Collection<PluginEvent>();
        }

        public void Execute(IServiceProvider serviceProvider)
        {
            IPluginExecutionContext context =
                (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

            ITracingService tracingService =
                (ITracingService)serviceProvider.GetService(typeof(ITracingService));

            if (context == null)
            {
                throw new InvalidPluginExecutionException("Le contexte d'exécution du plugin est introuvable.");
            }

            PluginEvent pluginEvent = RegisteredEvents.FirstOrDefault(e =>
                (int)e.Stage == context.Stage &&
                e.MessageName == context.MessageName &&
                e.EntityName == context.PrimaryEntityName
            );

            if (pluginEvent == null)
            {
                tracingService?.Trace(
                    $"Aucun événement enregistré pour Stage={context.Stage}, Message={context.MessageName}, Entity={context.PrimaryEntityName}"
                );

                return;
            }

            pluginEvent.PluginAction?.Invoke(serviceProvider);
        }
    }
}