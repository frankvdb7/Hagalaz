using System.Collections.Immutable;
using System.Linq;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Services;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MagicMiscSpellCatalogTests
{
    [TestMethod]
    public void CreateReadModel_MapsAllSupportedRequirementsAndExperience()
    {
        var definitions = MagicMiscSpellCatalog.CreateReadModel(CreateDefinitions());

        AssertDefinition(definitions[MagicMiscSpellId.BonesToBananas], 15, 25, [RuneType.Earth, RuneType.Water, RuneType.Nature], [2, 2, 1]);
        AssertDefinition(definitions[MagicMiscSpellId.BonesToPeaches], 60, 35.5, [RuneType.Nature, RuneType.Water, RuneType.Earth], [2, 4, 4]);
        AssertDefinition(definitions[MagicMiscSpellId.LowLevelAlchemy], 21, 31, [RuneType.Fire, RuneType.Nature], [3, 1]);
        AssertDefinition(definitions[MagicMiscSpellId.HighLevelAlchemy], 55, 65, [RuneType.Fire, RuneType.Nature], [5, 1]);
        AssertDefinition(definitions[MagicMiscSpellId.EnchantSapphire], 7, 17.5, [RuneType.Cosmic, RuneType.Water], [1, 1]);
        AssertDefinition(definitions[MagicMiscSpellId.EnchantOnyx], 87, 97, [RuneType.Cosmic, RuneType.Earth, RuneType.Fire], [1, 20, 20]);
    }

    [TestMethod]
    public void CreateReadModel_RequirementCopiesCannotChangeValidatedCatalogCosts()
    {
        var definitions = MagicMiscSpellCatalog.CreateReadModel(CreateDefinitions());
        var definition = definitions[MagicMiscSpellId.LowLevelAlchemy];
        ImmutableArray<RuneType> immutableRunes = definition.RequiredRunes;
        ImmutableArray<int> immutableCounts = definition.RequiredRuneCounts;
        var runeCopy = immutableRunes.ToArray();
        var countCopy = immutableCounts.ToArray();

        runeCopy[0] = RuneType.Air;
        countCopy[0] = 0;

        var sharedDefinition = definitions[MagicMiscSpellId.LowLevelAlchemy];
        Assert.AreEqual(RuneType.Fire, sharedDefinition.RequiredRunes[0]);
        Assert.AreEqual(3, sharedDefinition.RequiredRuneCounts[0]);
    }

    [TestMethod]
    public void CreateReadModel_RejectsMissingDefinition()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => MagicMiscSpellCatalog.CreateReadModel(CreateDefinitions().Where(definition => definition.SpellId != "LowLevelAlchemy")));

        StringAssert.Contains(exception.Message, "LowLevelAlchemy");
    }

    [TestMethod]
    public void CreateReadModel_RejectsDuplicateDefinition()
    {
        var definitions = CreateDefinitions().ToList();
        definitions.Add(CreateDefinitions()[0]);

        var exception = Assert.Throws<InvalidOperationException>(() => MagicMiscSpellCatalog.CreateReadModel(definitions));

        StringAssert.Contains(exception.Message, "Duplicate");
    }

    [TestMethod]
    [DataRow("not-a-spell", (byte)15, 25.0, "557,555,561", "2,2,1")]
    [DataRow("BonesToBananas", (byte)100, 25.0, "557,555,561", "2,2,1")]
    [DataRow("BonesToBananas", (byte)15, 0.0, "557,555,561", "2,2,1")]
    [DataRow("BonesToBananas", (byte)15, 25.0, "557,555,561", "2,1")]
    [DataRow("BonesToBananas", (byte)15, 25.0, "999999", "1")]
    public void CreateReadModel_RejectsInvalidDefinition(string id, byte level, double experience, string runes, string counts)
    {
        var definition = CreateDefinitions()[0];
        definition.SpellId = id;
        definition.RequiredLevel = level;
        definition.BaseExperience = (decimal)experience;
        definition.RequiredRunes = runes;
        definition.RequiredRuneCounts = counts;
        var definitions = CreateDefinitions().Where(row => row.SpellId != "BonesToBananas").Append(definition);

        Assert.Throws<InvalidOperationException>(() => MagicMiscSpellCatalog.CreateReadModel(definitions));
    }

    private static SkillsMagicMiscSpellDefinition[] CreateDefinitions() =>
        Hagalaz.Database.Migrations.Seeding.MagicMiscSpellDefinitionSeeder.CreateDefinitions()
            .Select(row => new SkillsMagicMiscSpellDefinition
            {
                SpellId = row.SpellId, RequiredLevel = row.RequiredLevel, BaseExperience = row.BaseExperience,
                RequiredRunes = row.RequiredRunes, RequiredRuneCounts = row.RequiredRuneCounts
            }).ToArray();

    private static void AssertDefinition(MagicMiscSpellDto definition, int level, double experience, RuneType[] runes, int[] counts)
    {
        Assert.AreEqual(level, definition.RequiredLevel);
        Assert.AreEqual(experience, definition.BaseExperience);
        CollectionAssert.AreEqual(runes, definition.RequiredRunes.ToArray());
        CollectionAssert.AreEqual(counts, definition.RequiredRuneCounts.ToArray());
    }
}
