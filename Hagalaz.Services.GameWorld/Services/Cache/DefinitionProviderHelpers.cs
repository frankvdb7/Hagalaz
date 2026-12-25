using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Cache.Abstractions.Types;

namespace Hagalaz.Services.GameWorld.Services.Cache
{
    internal static class DefinitionProviderHelpers
    {
        public static TDefinition[] GetRange<TType, TEntity, TDefinition>(
            ITypeProvider<TType> typeProvider,
            int startTypeId,
            int endTypeId,
            Func<HashSet<ushort>, Dictionary<ushort, TEntity>> loadEntities,
            Func<TType, TEntity?, TDefinition> createDefinition)
            where TType : class, IType
            where TEntity : class
        {
            var types = typeProvider.GetRange(startTypeId, endTypeId);
            var typeIds = Enumerable.Range(startTypeId, endTypeId - startTypeId).Select(id => (ushort)id).ToHashSet();
            var entities = loadEntities(typeIds);

            var definitions = new TDefinition[types.Length];
            for (var i = 0; i < types.Length; i++)
            {
                var type = types[i];
                entities.TryGetValue((ushort)type.Id, out var entity);
                definitions[i] = createDefinition(type, entity);
            }

            return definitions;
        }
    }
}
