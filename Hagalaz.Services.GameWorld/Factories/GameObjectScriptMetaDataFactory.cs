using System.Collections.Generic;
using System.Threading;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Services.GameWorld.Providers;

namespace Hagalaz.Services.GameWorld.Factories
{
    public class GameObjectScriptMetaDataFactory : IGameObjectScriptFactory
    {
        private readonly IServiceDescriptorProvider _serviceDescriptorProvider;

        public GameObjectScriptMetaDataFactory(IServiceDescriptorProvider serviceDescriptorProvider) =>
            _serviceDescriptorProvider = serviceDescriptorProvider;

        public IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts(CancellationToken cancellationToken = default) =>
            ScriptMetaDataFactory.GetScriptsAsync<IGameObjectScript, GameObjectScriptMetaDataAttribute>(
                _serviceDescriptorProvider,
                metaData => metaData.ObjectIds,
                cancellationToken);
    }
}