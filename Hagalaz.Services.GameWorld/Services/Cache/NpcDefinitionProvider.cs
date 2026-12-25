using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Services.GameWorld.Data;
using System.Linq;
using GameNpcDefinition = Hagalaz.Services.GameWorld.Data.Model.NpcDefinition;

namespace Hagalaz.Services.GameWorld.Services.Cache
{
    public class NpcDefinitionProvider : ITypeProvider<INpcDefinition>
    {
        private readonly ITypeProvider<INpcType> _npcTypeProvider;
        private readonly INpcDefinitionRepository _repository;

        public NpcDefinitionProvider(ITypeProvider<INpcType> npcTypeProvider, INpcDefinitionRepository repository)
        {
            _npcTypeProvider = npcTypeProvider;
            _repository = repository;
        }

        public int ArchiveSize => _npcTypeProvider.ArchiveSize;

        public INpcDefinition Get(int typeId)
        {
            var npcType = _npcTypeProvider.Get(typeId);
            var npcDefinitionEntity = _repository.FindAll().FirstOrDefault(d => d.NpcId == (ushort)typeId);
            return CreateDefinition(npcType, npcDefinitionEntity);
        }

        public INpcDefinition[] GetRange(int startTypeId, int endTypeId) =>
            DefinitionProviderHelpers.GetRange<INpcType, Hagalaz.Data.Entities.NpcDefinition, INpcDefinition>(
                _npcTypeProvider,
                startTypeId,
                endTypeId,
                typeIds => _repository.FindAll().Where(d => typeIds.Contains(d.NpcId)).ToDictionary(d => d.NpcId),
                CreateDefinition);

        public INpcDefinition[] GetAll()
        {
            var count = ArchiveSize;
            return GetRange(0, count);
        }

        private static GameNpcDefinition CreateDefinition(INpcType npcType, Hagalaz.Data.Entities.NpcDefinition? entity)
        {
            var definition = new GameNpcDefinition(npcType);
            if (entity != null)
            {
                definition.ApplyDatabaseDefinition(entity);
            }

            return definition;
        }
    }
}