using Hagalaz.Database.Migrations.Seeding;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
public sealed class MagicMiscSpellDefinitionSeedDataTests
{
    [TestMethod]
    public void CreateDefinitions_PreservesEverySupportedSpellValue()
    {
        var definitions = MagicMiscSpellDefinitionSeeder.CreateDefinitions().ToDictionary(definition => definition.SpellId);

        Assert.HasCount(10, definitions);
        AssertDefinition(definitions["BonesToBananas"], 15, 25m, "557,555,561", "2,2,1");
        AssertDefinition(definitions["BonesToPeaches"], 60, 35.5m, "561,555,557", "2,4,4");
        AssertDefinition(definitions["LowLevelAlchemy"], 21, 31m, "554,561", "3,1");
        AssertDefinition(definitions["HighLevelAlchemy"], 55, 65m, "554,561", "5,1");
        AssertDefinition(definitions["EnchantSapphire"], 7, 17.5m, "564,555", "1,1");
        AssertDefinition(definitions["EnchantEmerald"], 27, 37m, "564,556", "1,3");
        AssertDefinition(definitions["EnchantRuby"], 49, 59m, "564,554", "1,5");
        AssertDefinition(definitions["EnchantDiamond"], 57, 67m, "564,557", "1,10");
        AssertDefinition(definitions["EnchantDragonstone"], 68, 78m, "564,555,557", "1,15,15");
        AssertDefinition(definitions["EnchantOnyx"], 87, 97m, "564,557,554", "1,20,20");
    }

    private static void AssertDefinition(Hagalaz.Data.Entities.SkillsMagicMiscSpellDefinition definition, byte level, decimal experience, string runes, string counts)
    {
        Assert.AreEqual(level, definition.RequiredLevel);
        Assert.AreEqual(experience, definition.BaseExperience);
        Assert.AreEqual(runes, definition.RequiredRunes);
        Assert.AreEqual(counts, definition.RequiredRuneCounts);
    }
}
