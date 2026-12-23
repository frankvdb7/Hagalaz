using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Skills.Firemaking;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseChapelLampObject(HouseConstructionInteraction construction, IGameObjectService objects, IRsTaskService scheduler)
    : HouseFurnitureObject(construction)
{
    private ConstructionChapelLampContent Config => Construction.Catalog.HouseContent.Features!.ChapelLamp;
    private RsTask? _burnout;

    public override void OnDestroy() => _burnout?.Cancel();

    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType) =>
        clickType == GameObjectClickType.Option1Click && TryLight(clicker);

    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        ((used.Id == FiremakingConstants.Tinderbox || used.Id == Config.IncenseItemId) && TryLight(character, used)) ||
        base.UseItemOnGameObject(used, character);

    private bool TryLight(ICharacter character, IItem? used = null)
    {
        if (Construction.FindInstalledFurniture(character, Owner) is not { } recipe ||
            recipe.HotspotGroup != ConstructionFurnitureGroup.ChapelLamp || recipe.ObjectId != Owner.Id)
            return false;

        var usesIncense = recipe.Content.BurnsIncense;
        if (!usesIncense && used?.Id == Config.IncenseItemId)
            return false;

        var inventory = character.Inventory;
        if (!inventory.Items.Contains(FiremakingConstants.Tinderbox))
        {
            character.SendChatMessage("You need a tinderbox to light this.");
            return true;
        }

        if (usesIncense && !ConsumeIncense(character, used))
            return true;

        character.FaceLocation(Owner.Location, Owner.SizeX, Owner.SizeY);
        character.QueueAnimation(Animation.Create(733));
        SetModel(recipe.Content.LitObjectId);
        _burnout = new RsTask(() =>
        {
            _burnout = null;
            SetModel(recipe.ObjectId);
        }, Config.BurnTicks);
        scheduler.Schedule(_burnout);
        return true;
    }

    private bool ConsumeIncense(ICharacter character, IItem? used)
    {
        var incense = used?.Id == Config.IncenseItemId ? used : character.Inventory.Items.GetById(Config.IncenseItemId);
        if (incense is not null && character.Inventory.TryRemoveItemExact(incense))
            return true;

        character.SendChatMessage("You need clean marrentill to light this incense burner.");
        return false;
    }

    private void SetModel(int id) => objects.UpdateGameObject(new GameObjectUpdate { Instance = Owner, Id = id, Rotation = Owner.Rotation });
}
