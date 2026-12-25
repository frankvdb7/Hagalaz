using Hagalaz.Game.Abstractions.Model.Creatures.Characters;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CombatSpellMappingTests
{
    [TestMethod]
    [DataRow("StandartBook", MagicBook.StandardBook)]
    [DataRow("AncientBook", MagicBook.AncientBook)]
    [DataRow("LunarBook", MagicBook.LunarBook)]
    [DataRow("DungeoneeringBook", MagicBook.DungeoneeringBook)]
    public void Combat_definition_maps_the_spellbook(string persisted, MagicBook expected)
    {
        var dto = Create(persisted);

        Assert.AreEqual(expected, dto.SpellBook);
    }

    [TestMethod]
    public void Combat_definition_maps_requirements_experience_damage_and_autocast_config()
    {
        var dto = Create("AncientBook");

        Assert.AreEqual(25, dto.ButtonId);
        Assert.AreEqual(80, dto.RequiredLevel);
        Assert.AreEqual(45d, dto.BaseExperience);
        Assert.AreEqual(250, dto.BaseDamage);
        Assert.AreEqual(83, dto.AutoCastConfig);
        CollectionAssert.AreEqual(new[] { RuneType.Death, RuneType.Blood }, dto.RequiredRunes);
        CollectionAssert.AreEqual(new[] { 2, 4 }, dto.RequiredRunesCounts);
    }

    private static Hagalaz.Game.Abstractions.Services.Model.CombatSpellDto Create(string spellBook) =>
        SkillsMappings.ToCombatSpellDto(25, spellBook, 250, 45m, 0, 0, 0, 0, 83, 80, "560,565", "2,4");
}
