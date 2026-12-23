using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseCostumeStorageObject(HouseConstructionInteraction construction, IHouseFeatureService features,
    HouseConstructionMenu menu) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (Construction.FindInstalledFurniture(clicker, Owner) is not { Content.StorageCapacity: > 0 } furnishing)
            return false;

        if (furnishing.Content.OpenObjectId > 0)
        {
            if (clickType == GameObjectClickType.Option1Click && Owner.Id == furnishing.ObjectId)
            {
                SwapState(clicker, furnishing.Content.OpenObjectId);
                return true;
            }

            if (clickType == GameObjectClickType.Option2Click && Owner.Id == furnishing.Content.OpenObjectId)
            {
                SwapState(clicker, furnishing.ObjectId);
                return true;
            }

            if (clickType == GameObjectClickType.Option1Click && Owner.Id == furnishing.Content.OpenObjectId)
            {
                menu.OfferCostumeStorage(clicker, Owner, furnishing);
                return true;
            }

            return false;
        }

        if (clickType != GameObjectClickType.Option1Click)
            return false;

        menu.OfferCostumeStorage(clicker, Owner, furnishing);
        return true;
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        if (base.UseItemOnGameObject(used, character))
            return true;

        if (Construction.FindInstalledFurniture(character, Owner) is not { Content.StorageCapacity: > 0 } furnishing)
            return false;

        if (furnishing.Content.OpenObjectId > 0 && Owner.Id == furnishing.ObjectId)
        {
            character.SendChatMessage("Open it first before storing items.");
            return true;
        }

        features.QueueStoreCostumeItem(character, Owner, used.Id);
        return true;
    }

    private void SwapState(ICharacter clicker, int nextId) =>
        clicker.ServiceProvider.GetRequiredService<IGameObjectService>()
            .UpdateGameObject(new GameObjectUpdate { Instance = Owner, Id = nextId, Rotation = Owner.Rotation });
}
