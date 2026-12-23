using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Game.Abstractions.Services.Model;

public sealed record HousePortalDestination(string Key, int SpellButtonId, int ModelOffset)
{
    public TeleportSpellDto? FindSpell(ITeleportSpellCatalog catalog) =>
        catalog.Teleports.SingleOrDefault(spell => spell.SpellBook == MagicBook.StandardBook && spell.ButtonId == SpellButtonId);
}
