using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Dialogues.Generic;

namespace Hagalaz.Game.Scripts.Skills.Smithing;

/// <summary>
/// Handles Smithing interactions while recipe definitions are supplied by <see cref="ISmithingService"/>.
/// </summary>
public static class Smithing
{
    /// <summary>
    /// Opens the forging interface for the first supported bar in the character's inventory.
    /// </summary>
    public static bool Smith(ICharacter character)
    {
        var smithingService = character.ServiceProvider.GetRequiredService<ISmithingService>();
        for (short i = 0; i < character.Inventory.Items.Capacity; i++)
        {
            var item = character.Inventory.Items[i];
            if (item == null)
            {
                continue;
            }

            if (smithingService.FindByBarId(item.Id) != null)
            {
                return Smith(character, item);
            }
        }

        return false;
    }

    /// <summary>
    /// Opens the forging interface for the given bar.
    /// </summary>
    public static bool Smith(ICharacter character, IItem? item)
    {
        if (item == null)
        {
            return false;
        }

        if (!character.Inventory.Items.Contains(2347))
        {
            character.SendChatMessage("You need a hammer in order to work with a " + item.Name.ToLower() + ".");
            return false;
        }

        var definition = character.ServiceProvider.GetRequiredService<ISmithingService>().FindByBarId(item.Id);
        if (definition == null)
        {
            return false;
        }

        var smithingInterfaceScript = character.ServiceProvider.GetRequiredService<SmithingInterface>();
        smithingInterfaceScript.Definition = definition;
        character.Widgets.OpenWidget(300, 0, smithingInterfaceScript, false);
        return true;
    }

    /// <summary>
    /// Offers the supported bars whose ore requirements are present in the character's inventory.
    /// </summary>
    public static void Smelt(ICharacter character)
    {
        var smithingService = character.ServiceProvider.GetRequiredService<ISmithingService>();
        var products = new HashSet<int>();
        foreach (var definition in smithingService.FindAll())
        {
            var hasResources = false;
            foreach (var ore in definition.RequiredOres)
            {
                hasResources = character.Inventory.Items.Contains(ore.Id, ore.Count);
            }

            if (hasResources)
            {
                products.Add(definition.BarId);
            }
        }

        if (products.Count <= 0)
        {
            character.SendChatMessage("You do not have any ores to smelt.");
            return;
        }

        var itemService = character.ServiceProvider.GetRequiredService<IItemService>();
        var dialogue = character.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
        dialogue.ProductIds = products.ToArray();
        dialogue.PerformMakeProductCallback = (itemID, count) =>
        {
            var definition = smithingService.FindByBarId(itemID);
            if (definition == null)
            {
                return false;
            }

            if (character.Statistics.GetSkillLevel(StatisticsConstants.Smithing) < definition.RequiredSmithingLevel)
            {
                character.SendChatMessage("You need a Smithing level of at least " + definition.RequiredSmithingLevel + " to smelt " +
                                          itemService.FindItemDefinitionById(definition.BarId).Name.ToLower() + ".");
                return false;
            }

            if (count <= 0)
            {
                count = 1;
            }

            var task = character.ServiceProvider.GetRequiredService<SmeltTask>();
            task.Definition = definition;
            task.TotalSmeltCount = count;
            character.QueueTask(task);
            return true;
        };
        dialogue.Info = "How many bars you would like to smelt?<br>Choose a number, then click the bar to begin.";
        dialogue.SetMaxCount(character.Inventory.Items.Capacity, false);
        dialogue.SetCurrentCount(character.Inventory.Items.Capacity, false);
        InteractiveDialogueScript.OpenInteractiveDialogue(character, dialogue);
    }
}
