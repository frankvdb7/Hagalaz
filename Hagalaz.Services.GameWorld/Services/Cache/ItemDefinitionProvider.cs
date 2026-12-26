using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Services.GameWorld.Data;
using System.Linq;
using GameItemDefinition = Hagalaz.Services.GameWorld.Data.Model.ItemDefinition;

namespace Hagalaz.Services.GameWorld.Services.Cache
{
    public class ItemDefinitionProvider : ITypeProvider<IItemDefinition>
    {
        private readonly ITypeProvider<IItemType> _itemTypeProvider;
        private readonly IItemDefinitionRepository _repository;

        public ItemDefinitionProvider(ITypeProvider<IItemType> itemTypeProvider, IItemDefinitionRepository repository)
        {
            _itemTypeProvider = itemTypeProvider;
            _repository = repository;
        }

        public int ArchiveSize => _itemTypeProvider.ArchiveSize;

        public IItemDefinition Get(int typeId)
        {
            var itemType = _itemTypeProvider.Get(typeId);
            var itemDefinitionEntity = _repository.FindAll().FirstOrDefault(d => d.Id == (ushort)typeId);
            return CreateDefinition(itemType, itemDefinitionEntity);
        }

        public IItemDefinition[] GetRange(int startTypeId, int endTypeId) =>
            DefinitionProviderHelpers.GetRange<IItemType, Hagalaz.Data.Entities.ItemDefinition, IItemDefinition>(
                _itemTypeProvider,
                startTypeId,
                endTypeId,
                typeIds => _repository.FindAll().Where(d => typeIds.Contains(d.Id)).ToDictionary(d => d.Id),
                CreateDefinition);

        public IItemDefinition[] GetAll()
        {
            var count = ArchiveSize;
            return GetRange(0, count);
        }

        private static GameItemDefinition CreateDefinition(IItemType itemType, Hagalaz.Data.Entities.ItemDefinition? entity)
        {
            var definition = new GameItemDefinition(itemType);
            if (entity != null)
            {
                definition.ApplyDatabaseDefinition(entity);
            }

            return definition;
        }
    }
}