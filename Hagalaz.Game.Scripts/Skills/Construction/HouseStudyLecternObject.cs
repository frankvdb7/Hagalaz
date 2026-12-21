using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseStudyLecternObject(HouseConstructionInteraction construction, IItemBuilder items,
    ITeleportSpellCatalog teleports, IMagicMiscSpellCatalog miscSpells) : HouseFurnitureObject(construction)
{
    private ConstructionLecternContent Config => Construction.Catalog.HouseContent.Features!.Lectern;

    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { HotspotGroup: var group } lectern ||
            group != ConstructionFurnitureGroup.StudyLectern)
            return false;

        var tier = lectern.Content.LecternEagleTier;
        var maximum = clicker.Inventory.Items.GetCountById(Config.SoftClayItemId);
        if (maximum == 0)
        {
            clicker.SendChatMessage("You need soft clay to make a tablet.");
            return true;
        }

        var options = (from tablet in Config.TeleportTablets
                      where tablet.RequiredEagleTier <= tier
                      from spell in teleports.Teleports
                      where spell.SpellBook == MagicBook.StandardBook && spell.ButtonId == tablet.SpellButtonId
                      select (tablet.TabletItemId, spell)).ToDictionary(option => option.TabletItemId,
                          option => (option.spell.RequiredLevel, option.spell.RequiredRunes, option.spell.RequiredRuneCounts, option.spell.Experience));
        if (lectern.Content.LecternDemonTier is > 0 and var demonTier)
        {
            foreach (var enchant in Config.EnchantTablets.Where(tablet => tablet.RequiredDemonTier <= demonTier))
                if (miscSpells.GetDefinition(enchant.SpellId) is { } definition)
                    options.Add(enchant.TabletItemId, (definition.RequiredLevel, definition.RequiredRunes, definition.RequiredRuneCounts, definition.BaseExperience));
        }
        var dialogue = clicker.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
        dialogue.ProductIds = options.Keys.ToArray();
        dialogue.Options = InteractiveDialogueOptions.Make;
        dialogue.Info = "Choose a tablet to make.";
        dialogue.SetMaxCount(maximum, false);
        dialogue.SetCurrentCount(1, false);
        var accepted = false;
        dialogue.PerformMakeProductCallback = (tablet, count) =>
        {
            if (!accepted && count > 0 && options.TryGetValue(tablet, out var spell))
            {
                accepted = true;
                clicker.QueueTask(new TabletTask(clicker, Math.Min(count, maximum),
                    () => !TryMakeTablet(clicker, lectern.Key, tablet, spell.RequiredLevel,
                        [.. spell.RequiredRunes], [.. spell.RequiredRuneCounts], spell.Experience)));
            }
            return true;
        };
        InteractiveDialogueScript.OpenInteractiveDialogue(clicker, dialogue);
        return true;
    }

    private bool TryMakeTablet(ICharacter character, ConstructionFurnitureKey key, int tablet, int level,
        RuneType[] runes, int[] counts, double experience)
    {
        if (Construction.FindInstalledFurniture(character, Owner)?.Key != key ||
            !character.Magic.CheckMagicLevel(level) || !character.Magic.CheckRunes(runes, counts))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(Config.SoftClayItemId).WithCount(1).Build()))
        {
            character.SendChatMessage("You need soft clay to make a tablet.");
            return false;
        }

        character.Magic.RemoveRunes(runes, counts);
        if (!character.Inventory.AddItem(items.Create().WithId(tablet).WithCount(1).Build()))
            return false;

        transaction.Commit();
        character.Statistics.AddExperience(StatisticsConstants.Magic, experience);
        return true;
    }

    private sealed class TabletTask : MakeProductTask
    {
        private readonly ICharacter _character;
        private readonly EventHappened _interrupt;

        public TabletTask(ICharacter character, int count, Func<bool> stop) : base(count, 7, stop)
        {
            _character = character;
            _interrupt = character.RegisterEventHandler<CreatureInterruptedEvent>(_ =>
            {
                Cancel();
                return false;
            });
        }

        public override void Cancel()
        {
            if (IsCancelled)
                return;
            base.Cancel();
            _character.UnregisterEventHandler<CreatureInterruptedEvent>(_interrupt);
        }
    }
}
