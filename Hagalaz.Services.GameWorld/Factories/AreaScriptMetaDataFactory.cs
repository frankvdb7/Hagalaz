using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Services.GameWorld.Providers;

namespace Hagalaz.Services.GameWorld.Factories
{
    public class AreaScriptMetaDataFactory : IAreaScriptFactory
    {
        private readonly IServiceDescriptorProvider _serviceDescriptorProvider;

        public AreaScriptMetaDataFactory(IServiceDescriptorProvider serviceDescriptorProvider) =>
            _serviceDescriptorProvider = serviceDescriptorProvider;

        public IAsyncEnumerable<(int areaId, Type scriptType)> GetScripts() =>
            ScriptMetaDataFactory.GetScriptsAsync<IAreaScript, AreaScriptMetaDataAttribute>(
                _serviceDescriptorProvider,
                metaData => metaData.AreaIds);
    }
}