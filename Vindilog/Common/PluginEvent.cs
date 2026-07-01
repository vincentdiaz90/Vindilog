using System;

namespace Vindilog.Plugins.Common
{
    public class PluginEvent
    {
        public eStage Stage { get; set; }

        public string MessageName { get; set; }

        public string EntityName { get; set; }

        public Action<IServiceProvider> PluginAction { get; set; }
    }
}