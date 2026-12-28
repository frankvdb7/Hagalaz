using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Services.GameWorld.Providers;

namespace Hagalaz.Services.GameWorld.Factories
{
    public class WidgetScriptMetaDataFactory : IWidgetScriptFactory
    {
        private readonly IServiceDescriptorProvider _serviceDescriptorProvider;

        public WidgetScriptMetaDataFactory(IServiceDescriptorProvider serviceDescriptorProvider) =>
            _serviceDescriptorProvider = serviceDescriptorProvider;

        public IAsyncEnumerable<(int widgetId, Type scriptType)> GetScripts() =>
            ScriptMetaDataFactory.GetScriptsAsync<IWidgetScript, WidgetScriptMetaData>(
                _serviceDescriptorProvider,
                metaData => metaData.WidgetIds);
    }
}