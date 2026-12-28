using System.Collections.Generic;
using System.Threading;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Services.GameWorld.Providers;

namespace Hagalaz.Services.GameWorld.Factories
{
    public class ItemScriptMetaDataFactory : IItemScriptFactory
    {
        private readonly IServiceDescriptorProvider _serviceDescriptorProvider;

        public ItemScriptMetaDataFactory(IServiceDescriptorProvider serviceDescriptorProvider) =>
            _serviceDescriptorProvider = serviceDescriptorProvider;

        public IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts(CancellationToken cancellationToken = default) =>
            ScriptMetaDataFactory.GetScriptsAsync<IItemScript, ItemScriptMetaDataAttribute>(
                _serviceDescriptorProvider,
                metaData => metaData.ItemIds,
                cancellationToken);
    }
}