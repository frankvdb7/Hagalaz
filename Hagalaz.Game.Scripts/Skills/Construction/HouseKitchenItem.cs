using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Scripts.Model.Items;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenItem(IPlayerOwnedHouseService houses, IItemBuilder items, HouseTea tea, IConstructionCatalog catalog) : ItemScript, IHouseSupplyItemScript
{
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
        var effect = catalog.KitchenContent.Drinks.FirstOrDefault(definition => definition.ItemId == item.Id);
        if (clickType != ComponentClickType.LeftClick || (effect is null && teaBoost == 0))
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

        var containerId = teaBoost > 0 ? emptyCupId : effect!.EmptyContainerItemId;
        character.Inventory.ReplaceItem(slot, items.Create().WithId(containerId).Build());
        character.AddState(new EatingState { TicksLeft = 2 });
        character.QueueAnimation(Animation.Create(829));
        character.SendChatMessage($"You drink the {item.Name}.");
        var stats = character.Statistics;
        if (effect is { Healing: > 0 })
            stats.HealLifePoints(effect.Healing, stats.GetMaximumLifePoints());
        var skill = effect?.SkillId ?? StatisticsConstants.Construction;
        var level = stats.LevelForExperience(skill);
        var boost = (effect?.FlatBoost ?? teaBoost) + level * (effect?.PercentBoost ?? 0) / 100;
        if (boost > 0)
            stats.HealSkill(skill, level + boost, boost);

        var attackDrain = (effect?.AttackDrain ?? 0) + stats.LevelForExperience(StatisticsConstants.Attack) * (effect?.AttackDrainPercent ?? 0) / 100;
        if (attackDrain > 0)
            stats.SetSkillLevel(StatisticsConstants.Attack, Math.Max(0, stats.GetSkillLevel(StatisticsConstants.Attack) - attackDrain));
        if (effect is { StrengthDrain: > 0 })
            stats.SetSkillLevel(StatisticsConstants.Strength, Math.Max(0, stats.GetSkillLevel(StatisticsConstants.Strength) - effect.StrengthDrain));
    }
}
