using System;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Model.Items;

namespace Hagalaz.Game.Scripts.Skills.Construction;

[ItemScriptMetaData([7688, 7690, 7691, 7692, 7694, 7696, 7698, 7700, 7702, 7704, 7706, 7708, 7710, 7712, 7714,
    7716, 7718, 7720, 7722, 7724, 7726, 7728, 7730, 7731, 7732, 7733, 7734, 7735, 7736, 7737, 7738,
    7740, 7742, 7744, 7746, 7748, 7752, 7754])]
public sealed class HouseKitchenItem(IPlayerOwnedHouseService houses, IItemBuilder items, HouseTea tea) : ItemScript
{
    public override bool IsHouseSupply => true;

    public override bool CanTradeItem(IItem item, ICharacter character) => false;

    public override bool CanDropItem(IItem item, ICharacter character) => false;

    public override bool UseItemOnItem(IItem used, IItem usedWith, ICharacter character) =>
        tea.TryPrepare(character, used, usedWith);

    public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
    {
        if (clickType is ComponentClickType.Option2Click or ComponentClickType.Option3Click &&
            tea.TryEmpty(character, item, isCup: clickType == ComponentClickType.Option2Click))
            return;

        var (emptyCupId, teaBoost) = tea.GetDrink(item);
        var effects = item.Id switch
        {
            7740 => (StatisticsConstants.Strength, 0, 4, 0, 7, 0, 10),
            7752 => (StatisticsConstants.Farming, 1, 0, 2, 0, 2, 20),
            7744 => (StatisticsConstants.Strength, 2, 0, 4, 0, 0, 10),
            7746 => (StatisticsConstants.Herblore, 1, 0, 4, 0, 0, 10),
            7748 => (StatisticsConstants.Strength, 2, 0, 4, 0, 0, 10),
            7754 => (StatisticsConstants.Cooking, 1, 5, 2, 0, 2, 10),
            _ when teaBoost > 0 => (StatisticsConstants.Construction, teaBoost, 0, 0, 0, 0, 0),
            _ => default
        };
        var (skill, flatBoost, percentBoost, attackDrain, attackPercent, strengthDrain, healing) = effects;
        if (clickType != ComponentClickType.LeftClick || (healing == 0 && teaBoost == 0))
        {
            base.ItemClickedInInventory(clickType, item, character);
            return;
        }

        if (!houses.IsInHouse(character) || character.HasState<StunState>() || character.HasState<EatingState>() ||
            !character.EventManager.SendEvent(new EatAllowEvent(character, item)))
            return;

        character.Interrupt(this);
        var slot = character.Inventory.Items.GetInstanceSlot(item);
        if (slot < 0)
            return;

        var containerId = teaBoost > 0 ? emptyCupId : KitchenSupplies.BeerGlass;
        character.Inventory.ReplaceItem(slot, items.Create().WithId(containerId).Build());
        character.AddState(new EatingState { TicksLeft = 2 });
        character.QueueAnimation(Animation.Create(829));
        character.SendChatMessage($"You drink the {item.Name}.");
        var stats = character.Statistics;
        if (healing > 0)
            stats.HealLifePoints(healing, stats.GetMaximumLifePoints());
        var level = stats.LevelForExperience(skill);
        var boost = flatBoost + level * percentBoost / 100;
        if (boost > 0)
            stats.HealSkill(skill, level + boost, boost);

        attackDrain += stats.LevelForExperience(StatisticsConstants.Attack) * attackPercent / 100;
        if (attackDrain > 0)
            stats.SetSkillLevel(StatisticsConstants.Attack, Math.Max(0, stats.GetSkillLevel(StatisticsConstants.Attack) - attackDrain));
        if (strengthDrain > 0)
            stats.SetSkillLevel(StatisticsConstants.Strength, Math.Max(0, stats.GetSkillLevel(StatisticsConstants.Strength) - strengthDrain));
    }
}
