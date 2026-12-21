using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.GameObjects.Altars;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseChapelAltarObject(HouseConstructionInteraction construction, IPlayerOwnedHouseService houses,
    IHouseFeatureService features, IPrayerService prayer) : HouseFurnitureObject(construction)
{
    internal const int GildedAltarId = 13197;

    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click || OfferingMultiplier(clicker) <= 0)
            return false;

        GildedAltar.RestorePrayer(clicker);
        return true;
    }

    public override bool UseItemOnGameObject(IItem used, ICharacter character) =>
        (OfferingMultiplier(character) > 0 &&
            Prayer.Prayer.UseOnAltar(character, used, Owner, prayer, () => OfferingMultiplier(character))) ||
        base.UseItemOnGameObject(used, character);

    private double OfferingMultiplier(ICharacter character)
    {
        var multiplier = features.FindChapelOfferingMultiplier(character, Owner);
        if (multiplier > 0 || Owner.Id != GildedAltarId || houses.IsInHouse(character) || Owner.IsDisabled ||
            Owner.Location.Dimension != character.Location.Dimension || Owner.Location.Z != character.Location.Z ||
            !character.Location.WithinDistance(Owner.Location, 3))
            return multiplier;

        return 3.5;
    }
}
