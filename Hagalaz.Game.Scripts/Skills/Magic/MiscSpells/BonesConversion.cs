using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;

internal static class BonesConversion
{
    public static bool Cast(ICharacter caster, IItemBuilder itemBuilder, MagicMiscSpellDto definition, int productId)
    {
        if (!CheckRequirements(caster, definition))
            return false;

        RemoveRequirements(caster, definition);
        return TryConvert(caster, itemBuilder, productId, definition.BaseExperience);
    }

    public static bool CheckRequirements(ICharacter caster, MagicMiscSpellDto definition) =>
        caster.Magic.CheckMagicLevel(definition.RequiredLevel) &&
        caster.Magic.CheckRunes(definition.RequiredRunes.ToArray(), definition.RequiredRuneCounts.ToArray());

    public static void RemoveRequirements(ICharacter caster, MagicMiscSpellDto definition) =>
        caster.Magic.RemoveRunes(definition.RequiredRunes.ToArray(), definition.RequiredRuneCounts.ToArray());

    public static bool TryConvert(ICharacter caster, IItemBuilder itemBuilder, int productId, double experiencePerItem)
    {
        var removed = caster.Inventory.RemoveItem(itemBuilder.Create().WithId(526).WithCount(caster.Inventory.Items.Capacity).Build());
        removed += caster.Inventory.RemoveItem(itemBuilder.Create().WithId(532).WithCount(caster.Inventory.Items.Capacity).Build());
        if (removed <= 0)
        {
            caster.SendChatMessage("You don't have any bones to cast this spell on.");
            return false;
        }

        caster.QueueAnimation(Animation.Create(722));
        caster.QueueGraphic(Graphic.Create(141, 0, 100));
        caster.Inventory.AddItem(itemBuilder.Create().WithId(productId).WithCount(removed).Build());
        if (experiencePerItem > 0)
            caster.Statistics.AddExperience(StatisticsConstants.Magic, experiencePerItem * removed);
        return true;
    }
}
