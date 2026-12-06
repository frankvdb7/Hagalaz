using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Skills.Firemaking;
using Microsoft.Extensions.DependencyInjection;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseFireplaceObject(HouseConstructionInteraction construction) : GameObjectScript
{
    private const int FireplaceLog = 1511;
    private const int FireplaceExperience = 80;
    private const int FireplaceBurnTicks = 50;
    private RsTask? _fireplaceBurnout;

    protected override void Initialize() { }

    public override void OnDestroy() => _fireplaceBurnout?.Cancel();

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        if (construction.TryHandleClick(clicker, Owner, clickType))
            return;

        if (clickType == GameObjectClickType.Option1Click &&
            construction.FindInstalledFireplace(clicker, Owner) is { } fireplace && TryLightFireplace(clicker, fireplace))
            return;

        base.OnCharacterClickPerform(clicker, clickType);
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        if (construction.FindInstalledFireplace(character, Owner) is { } fireplace &&
            (used.Id == FireplaceLog || used.Id == FiremakingConstants.Tinderbox))
            return TryLightFireplace(character, fireplace, used.Id == FireplaceLog ? used : null);

        return construction.TryInstallFlatpack(used, character, Owner) || base.UseItemOnGameObject(used, character);
    }

    private bool TryLightFireplace(ICharacter character, ConstructionFurnitureDefinition furnishing, IItem? selectedLog = null)
    {
        if (Owner.Id != furnishing.ObjectId || furnishing.Content is not { LitObjectId: > 0 } content)
            return false;

        var inventory = character.Inventory;
        if (inventory.Items.GetById(FiremakingConstants.Tinderbox) is null)
        {
            character.SendChatMessage("You need a tinderbox to light the fireplace.");
            return true;
        }

        var log = selectedLog ?? inventory.Items.GetById(FireplaceLog);
        if (log is null)
        {
            character.SendChatMessage("You need regular logs to light the fireplace.");
            return true;
        }

        var objects = character.ServiceProvider.GetRequiredService<IGameObjectService>();
        var scheduler = character.ServiceProvider.GetRequiredService<IRsTaskService>();
        if (!inventory.TryRemoveItemExact(log))
            return true;

        character.FaceLocation(Owner.Location, Owner.SizeX, Owner.SizeY);
        character.QueueAnimation(Animation.Create(733));
        SetFireplaceObject(content.LitObjectId);
        _fireplaceBurnout = new RsTask(() =>
        {
            _fireplaceBurnout = null;
            SetFireplaceObject(furnishing.ObjectId);
        }, FireplaceBurnTicks);
        scheduler.Schedule(_fireplaceBurnout);
        character.Statistics.AddExperience(StatisticsConstants.Firemaking, FireplaceExperience);
        character.SendChatMessage("You light the fireplace.");
        return true;

        void SetFireplaceObject(int id) =>
            objects.UpdateGameObject(new GameObjectUpdate { Instance = Owner, Id = id, Rotation = Owner.Rotation });
    }
}
