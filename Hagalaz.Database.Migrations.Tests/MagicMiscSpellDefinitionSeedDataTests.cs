using Hagalaz.Database.Migrations.Seeding;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
public sealed class MagicMiscSpellDefinitionSeedDataTests
{
    [TestMethod]
    public void CreateDefinitions_PreservesEverySupportedSpellValue()
    {
        var definitions = MagicMiscSpellDefinitionSeeder.CreateDefinitions().ToDictionary(definition => definition.SpellId);

        Assert.HasCount(4, definitions);
        AssertDefinition(definitions["BonesToBananas"], 15, 25m, "557,555,561", "2,2,1");
        AssertDefinition(definitions["BonesToPeaches"], 60, 35.5m, "561,555,557", "2,4,4");
        AssertDefinition(definitions["LowLevelAlchemy"], 21, 31m, "554,561", "3,1");
        AssertDefinition(definitions["HighLevelAlchemy"], 55, 65m, "554,561", "5,1");
    }

    private static void AssertDefinition(Hagalaz.Data.Entities.SkillsMagicMiscSpellDefinition definition, byte level, decimal experience, string runes, string counts)
    {
        Assert.AreEqual(level, definition.RequiredLevel);
        Assert.AreEqual(experience, definition.BaseExperience);
        Assert.AreEqual(runes, definition.RequiredRunes);
        Assert.AreEqual(counts, definition.RequiredRuneCounts);
    }
}
