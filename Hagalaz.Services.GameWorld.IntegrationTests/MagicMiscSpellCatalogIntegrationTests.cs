using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MySql;

namespace Hagalaz.Services.GameWorld.IntegrationTests;

[TestClass]
[DoNotParallelize]
public sealed class MagicMiscSpellCatalogIntegrationTests
{
    private static MySqlContainer? _database;

    [ClassInitialize]
    public static async Task InitializeAsync(TestContext _) => _database = await GameWorldTestDatabase.StartAsync("hagalaz-gameworld-misc-spell-test");

    [ClassCleanup]
    public static Task CleanupAsync() => GameWorldTestDatabase.StopAsync(_database);

    [TestInitialize]
    public async Task ResetAsync()
    {
        await using var context = GameWorldTestDatabase.CreateContext(_database!);
        await context.SkillsMagicMiscSpellDefinitions.ExecuteDeleteAsync();
        context.SkillsMagicMiscSpellDefinitions.AddRange(CreateDefinitions());
        await context.SaveChangesAsync();
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_MapsEverySupportedSpellToAnInMemoryDefinition()
    {
        MagicMiscSpellCatalog catalog;
        await using (var provider = CreateProvider())
        {
            catalog = new MagicMiscSpellCatalog(provider);
            await catalog.LoadAsync();
        }

        AssertDefinition(catalog, MagicMiscSpellId.BonesToBananas, 15, 25, [RuneType.Earth, RuneType.Water, RuneType.Nature], [2, 2, 1]);
        AssertDefinition(catalog, MagicMiscSpellId.BonesToPeaches, 60, 35.5, [RuneType.Nature, RuneType.Water, RuneType.Earth], [2, 4, 4]);
        AssertDefinition(catalog, MagicMiscSpellId.LowLevelAlchemy, 21, 31, [RuneType.Fire, RuneType.Nature], [3, 1]);
        AssertDefinition(catalog, MagicMiscSpellId.HighLevelAlchemy, 55, 65, [RuneType.Fire, RuneType.Nature], [5, 1]);
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_FailsWhenASupportedDefinitionIsMissing()
    {
        await using (var context = GameWorldTestDatabase.CreateContext(_database!))
        {
            await context.SkillsMagicMiscSpellDefinitions.Where(definition => definition.SpellId == "LowLevelAlchemy").ExecuteDeleteAsync();
        }

        await using var provider = CreateProvider();
        var catalog = new MagicMiscSpellCatalog(provider);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.LoadAsync());

        StringAssert.Contains(exception.Message, "LowLevelAlchemy");
    }

    [TestMethod]
    [Timeout(120000)]
    public async Task LoadAsync_FailsWhenRuneRequirementsDoNotMatchTheirCounts()
    {
        await using (var context = GameWorldTestDatabase.CreateContext(_database!))
        {
            await context.SkillsMagicMiscSpellDefinitions.Where(definition => definition.SpellId == "LowLevelAlchemy")
                .ExecuteUpdateAsync(update => update.SetProperty(definition => definition.RequiredRuneCounts, "3"));
        }

        await using var provider = CreateProvider();
        var catalog = new MagicMiscSpellCatalog(provider);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.LoadAsync());

        StringAssert.Contains(exception.Message, "LowLevelAlchemy");
    }

    private static ServiceProvider CreateProvider() =>
        GameWorldTestDatabase.CreateServiceProvider(_database!, services => services.AddScoped<IMagicMiscSpellDefinitionRepository, MagicMiscSpellDefinitionRepository>());

    private static SkillsMagicMiscSpellDefinition[] CreateDefinitions() =>
    [
        new() { SpellId = "BonesToBananas", RequiredLevel = 15, BaseExperience = 25m, RequiredRunes = "557,555,561", RequiredRuneCounts = "2,2,1" },
        new() { SpellId = "BonesToPeaches", RequiredLevel = 60, BaseExperience = 35.5m, RequiredRunes = "561,555,557", RequiredRuneCounts = "2,4,4" },
        new() { SpellId = "LowLevelAlchemy", RequiredLevel = 21, BaseExperience = 31m, RequiredRunes = "554,561", RequiredRuneCounts = "3,1" },
        new() { SpellId = "HighLevelAlchemy", RequiredLevel = 55, BaseExperience = 65m, RequiredRunes = "554,561", RequiredRuneCounts = "5,1" }
    ];

    private static void AssertDefinition(MagicMiscSpellCatalog catalog, MagicMiscSpellId id, int level, double experience, RuneType[] runes, int[] counts)
    {
        var definition = catalog.GetDefinition(id);
        Assert.AreEqual(id, definition.Id);
        Assert.AreEqual(level, definition.RequiredLevel);
        Assert.AreEqual(experience, definition.BaseExperience);
        CollectionAssert.AreEqual(runes, definition.RequiredRunes);
        CollectionAssert.AreEqual(counts, definition.RequiredRuneCounts);
    }
}
