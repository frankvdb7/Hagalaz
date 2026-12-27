using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Woodcutting
{
    public class TreeScriptFactory : IGameObjectScriptFactory
    {
        private readonly IWoodcuttingService _woodcuttingService;

        public TreeScriptFactory(IWoodcuttingService woodcuttingService) => _woodcuttingService = woodcuttingService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var scriptType = typeof(Tree);
            var trees = await _woodcuttingService.FindAllTrees(cancellationToken);
            foreach (var tree in trees)
            {
                yield return (tree.Id, scriptType);
            }
        }
    }
}
