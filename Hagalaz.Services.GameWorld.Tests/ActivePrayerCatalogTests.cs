using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class ActivePrayerCatalogTests
{
    private static readonly (NormalPrayer Prayer, int Slot, int Level, int DrainMs, int ActivationBit, int[] Deactivates)[] _expectedStandard =
    [
        (NormalPrayer.ThickSkin, 0, 1, 1200, 0, [5, 12, 25, 27, 28, 29]),
        (NormalPrayer.BurstOfStrength, 1, 4, 1200, 1, [3, 4, 6, 11, 12, 14, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.ClarityOfThought, 2, 7, 1200, 2, [3, 4, 7, 11, 12, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.SharpEye, 3, 8, 1200, 18, [1, 2, 4, 6, 7, 11, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.MysticWill, 4, 9, 1200, 19, [1, 2, 3, 6, 7, 11, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.RockSkin, 5, 10, 600, 3, [0, 13, 25, 27, 28, 29]),
        (NormalPrayer.SuperhumanStrength, 6, 13, 600, 4, [1, 3, 4, 11, 12, 14, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.ImprovedReflexes, 7, 16, 600, 5, [2, 3, 4, 11, 12, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.RapidRestore, 8, 19, 3600, 6, []),
        (NormalPrayer.RapidHeal, 9, 22, 1800, 7, [26]),
        (NormalPrayer.ProtectItem, 10, 25, 1800, 8, []),
        (NormalPrayer.HawkEye, 11, 26, 600, 20, [1, 2, 3, 4, 6, 7, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.MysticLore, 12, 27, 600, 21, [1, 2, 3, 4, 6, 7, 11, 14, 15, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.SteelSkin, 13, 28, 300, 9, [0, 5, 25, 27, 28, 29]),
        (NormalPrayer.UltimateStrength, 14, 31, 300, 10, [1, 3, 4, 6, 11, 12, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.IncredibleReflexes, 15, 34, 300, 11, [2, 3, 4, 7, 11, 12, 20, 21, 25, 27, 28, 29]),
        (NormalPrayer.ProtectFromSummoning, 16, 35, 300, 24, []),
        (NormalPrayer.ProtectFromMagic, 17, 37, 300, 12, [18, 19, 22, 23, 24]),
        (NormalPrayer.ProtectFromRanged, 18, 40, 300, 13, [17, 19, 22, 23, 24]),
        (NormalPrayer.ProtectFromMelee, 19, 43, 300, 14, [17, 18, 22, 23, 24]),
        (NormalPrayer.EagleEye, 20, 44, 300, 22, [1, 2, 3, 4, 5, 6, 7, 11, 12, 14, 15, 21, 25, 27, 28, 29]),
        (NormalPrayer.MysticMight, 21, 45, 300, 23, [1, 2, 3, 4, 5, 6, 7, 11, 12, 14, 15, 20, 25, 27, 28, 29]),
        (NormalPrayer.Retribution, 22, 46, 1200, 15, [16, 17, 18, 19, 23, 24]),
        (NormalPrayer.Redemption, 23, 49, 600, 16, [16, 17, 18, 19, 22, 24]),
        (NormalPrayer.Smite, 24, 52, 180, 17, [16, 17, 18, 19, 22, 23]),
        (NormalPrayer.Chivalry, 25, 60, 180, 25, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 27, 28, 29]),
        (NormalPrayer.RapidRenewal, 26, 65, 240, 27, [9]),
        (NormalPrayer.Piety, 27, 70, 150, 26, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 28, 29]),
        (NormalPrayer.Rigour, 28, 74, 200, 29, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 27, 29]),
        (NormalPrayer.Augury, 29, 77, 180, 28, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 27, 28])
    ];

    private static readonly int[] _sapDeactivates = [10, 11, 12, 13, 14, 15, 16, 19];
    private static readonly int[] _leechDeactivates = [1, 2, 3, 4, 19];

    private static readonly (AncientCurses Curse, int Slot, int Level, int DrainMs, int[] Deactivates)[] _expectedCurses =
    [
        (AncientCurses.ProtectItem, 0, 50, 1800, []),
        (AncientCurses.SapWarrior, 1, 50, 240, _sapDeactivates),
        (AncientCurses.SapRanger, 2, 52, 240, _sapDeactivates),
        (AncientCurses.SapMage, 3, 54, 240, _sapDeactivates),
        (AncientCurses.SapSpirit, 4, 56, 240, _sapDeactivates),
        (AncientCurses.Berserker, 5, 59, 1800, []),
        (AncientCurses.DeflectSummoning, 6, 62, 300, [17, 18]),
        (AncientCurses.DeflectMagic, 7, 65, 300, [8, 9, 17, 18]),
        (AncientCurses.DeflectMissiles, 8, 68, 300, [7, 9, 17, 18]),
        (AncientCurses.DeflectMelee, 9, 71, 300, [7, 8, 17, 18]),
        (AncientCurses.LeechAttack, 10, 74, 360, _leechDeactivates),
        (AncientCurses.LeechRanged, 11, 76, 360, _leechDeactivates),
        (AncientCurses.LeechMagic, 12, 78, 360, _leechDeactivates),
        (AncientCurses.LeechDefence, 13, 80, 360, _leechDeactivates),
        (AncientCurses.LeechStrength, 14, 82, 360, _leechDeactivates),
        (AncientCurses.LeechEnergy, 15, 84, 360, _leechDeactivates),
        (AncientCurses.LeechSpecialAttack, 16, 86, 360, _leechDeactivates),
        (AncientCurses.Wrath, 17, 89, 1200, [6, 7, 8, 9, 18]),
        (AncientCurses.SoulSplit, 18, 92, 200, [6, 7, 8, 9, 17]),
        (AncientCurses.Turmoil, 19, 95, 200, [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16])
    ];

    [TestMethod]
    public async Task LoadAsync_PreservesEveryStandardPrayerAndAncientCurseDefinition()
    {
        var repository = Substitute.For<IActivePrayerDefinitionRepository>();
        repository.FindAllAsync(Arg.Any<CancellationToken>())
            .Returns(ActivePrayerDefinitionSeeder.CreateDefinitions());

        await using var provider = new ServiceCollection()
            .AddScoped(_ => repository)
            .BuildServiceProvider();

        var catalog = new ActivePrayerCatalog(provider);
        await catalog.LoadAsync();

        Assert.HasCount(30, catalog.StandardPrayers);
        Assert.HasCount(20, catalog.AncientCurses);

        foreach (var (prayer, slot, level, drainMs, bit, deactivates) in _expectedStandard)
        {
            var dto = catalog.GetDefinition(prayer);
            Assert.AreEqual(PrayerBook.StandardBook, dto.Book);
            Assert.AreEqual(slot, dto.SlotIndex);
            Assert.AreEqual(ActivePrayerKey.From(prayer), dto.PrayerKey);
            Assert.AreEqual(prayer, dto.StandardPrayer);
            Assert.IsNull(dto.AncientCurse);
            Assert.AreEqual(level, dto.RequiredLevel);
            Assert.AreEqual(drainMs, dto.BaseDrainIntervalMs);
            Assert.AreEqual(bit, dto.ActivationBit);
            CollectionAssert.AreEqual(deactivates, dto.DeactivatesSlots.ToArray(), $"Mismatch for {prayer}");
            Assert.IsTrue(catalog.TryGetStandardPrayer(slot, out var resolved));
            Assert.AreEqual(prayer, resolved);
        }

        foreach (var (curse, slot, level, drainMs, deactivates) in _expectedCurses)
        {
            var dto = catalog.GetDefinition(curse);
            Assert.AreEqual(PrayerBook.CursesBook, dto.Book);
            Assert.AreEqual(slot, dto.SlotIndex);
            Assert.AreEqual(ActivePrayerKey.From(curse), dto.PrayerKey);
            Assert.AreEqual(curse, dto.AncientCurse);
            Assert.IsNull(dto.StandardPrayer);
            Assert.AreEqual(level, dto.RequiredLevel);
            Assert.AreEqual(drainMs, dto.BaseDrainIntervalMs);
            Assert.AreEqual(slot, dto.ActivationBit);
            CollectionAssert.AreEqual(deactivates, dto.DeactivatesSlots.ToArray(), $"Mismatch for {curse}");
            Assert.IsTrue(catalog.TryGetAncientCurse(slot, out var resolved));
            Assert.AreEqual(curse, resolved);
        }
    }

    [TestMethod]
    public async Task Lookup_RejectsUnloadedCatalogNoneValuesAndBadSlots()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var unloaded = new ActivePrayerCatalog(provider);

        Assert.IsFalse(unloaded.TryGetDefinition(NormalPrayer.ThickSkin, out _));
        Assert.IsFalse(unloaded.TryGetDefinition(AncientCurses.Turmoil, out _));
        Assert.IsFalse(unloaded.TryGetStandardPrayer(0, out _));
        Assert.IsFalse(unloaded.TryGetAncientCurse(0, out _));
        Assert.Throws<InvalidOperationException>(() => unloaded.GetDefinition(NormalPrayer.ThickSkin));
        Assert.Throws<InvalidOperationException>(() => unloaded.GetDefinition(AncientCurses.Turmoil));

        var repository = Substitute.For<IActivePrayerDefinitionRepository>();
        repository.FindAllAsync(Arg.Any<CancellationToken>())
            .Returns(ActivePrayerDefinitionSeeder.CreateDefinitions());
        await using var loadedProvider = new ServiceCollection()
            .AddScoped(_ => repository)
            .BuildServiceProvider();
        var loaded = new ActivePrayerCatalog(loadedProvider);
        await loaded.LoadAsync();

        Assert.IsFalse(loaded.TryGetDefinition(NormalPrayer.None, out _));
        Assert.IsFalse(loaded.TryGetDefinition(default(NormalPrayer), out _));
        Assert.IsFalse(loaded.TryGetDefinition(AncientCurses.None, out _));
        Assert.IsFalse(loaded.TryGetDefinition(default(AncientCurses), out _));
        Assert.IsFalse(loaded.TryGetStandardPrayer(-1, out _));
        Assert.IsFalse(loaded.TryGetStandardPrayer(30, out _));
        Assert.IsFalse(loaded.TryGetAncientCurse(-1, out _));
        Assert.IsFalse(loaded.TryGetAncientCurse(20, out _));
        Assert.Throws<InvalidOperationException>(() => loaded.GetDefinition(NormalPrayer.None));
        Assert.Throws<InvalidOperationException>(() => loaded.GetDefinition(AncientCurses.None));
    }

    [TestMethod]
    public void ValueObjects_SupportOrdinalParsingSlotLookupAndDefaultNone()
    {
        Assert.AreEqual(NormalPrayer.None, default);
        Assert.IsTrue(default(NormalPrayer).IsNone);
        Assert.AreEqual(string.Empty, default(NormalPrayer).Value);
        Assert.AreEqual(-1, default(NormalPrayer).SlotIndex);
        Assert.IsTrue(NormalPrayer.TryParse("ThickSkin", out var thickSkin));
        Assert.AreEqual(NormalPrayer.ThickSkin, thickSkin);
        Assert.AreEqual(0, thickSkin.SlotIndex);
        Assert.AreEqual(PrayerBook.StandardBook, thickSkin.Book);
        Assert.IsFalse(NormalPrayer.TryParse("thickskin", out _));
        Assert.IsFalse(NormalPrayer.TryFromSlot(-1, out _));
        Assert.IsFalse(NormalPrayer.TryFromSlot(30, out _));
        Assert.IsTrue(NormalPrayer.TryFromSlot(29, out var augury));
        Assert.AreEqual(NormalPrayer.Augury, augury);

        Assert.AreEqual(AncientCurses.None, default);
        Assert.IsTrue(default(AncientCurses).IsNone);
        Assert.AreEqual(string.Empty, default(AncientCurses).Value);
        Assert.AreEqual(-1, default(AncientCurses).SlotIndex);
        Assert.IsTrue(AncientCurses.TryParse("Turmoil", out var turmoil));
        Assert.AreEqual(AncientCurses.Turmoil, turmoil);
        Assert.AreEqual(19, turmoil.SlotIndex);
        Assert.AreEqual(PrayerBook.CursesBook, turmoil.Book);
        Assert.IsFalse(AncientCurses.TryParse("turmoil", out _));
        Assert.IsFalse(AncientCurses.TryFromSlot(-1, out _));
        Assert.IsFalse(AncientCurses.TryFromSlot(20, out _));

        Assert.AreEqual(PrayerBook.StandardBook, default);
        Assert.AreEqual(nameof(PrayerBook.StandardBook), PrayerBook.StandardBook.Value);
        Assert.AreEqual(0, PrayerBook.StandardBook.ClientConfigValue);
        Assert.AreEqual(1395, PrayerBook.StandardBook.ActivationConfigId);
        Assert.AreEqual(30, PrayerBook.StandardBook.SlotCount);
        Assert.AreEqual(nameof(PrayerBook.CursesBook), PrayerBook.CursesBook.Value);
        Assert.AreEqual(1, PrayerBook.CursesBook.ClientConfigValue);
        Assert.AreEqual(1582, PrayerBook.CursesBook.ActivationConfigId);
        Assert.AreEqual(20, PrayerBook.CursesBook.SlotCount);
        Assert.IsTrue(PrayerBook.TryParse("StandardBook", out var standardBook));
        Assert.AreEqual(PrayerBook.StandardBook, standardBook);
        Assert.IsTrue(PrayerBook.TryParse("CursesBook", out var cursesBook));
        Assert.AreEqual(PrayerBook.CursesBook, cursesBook);
        Assert.IsFalse(PrayerBook.TryParse("standardbook", out _));
        Assert.IsTrue(PrayerBook.TryFromConfigValue(0, out var cfgStandard));
        Assert.AreEqual(PrayerBook.StandardBook, cfgStandard);
        Assert.IsTrue(PrayerBook.TryFromConfigValue(1, out var cfgCurses));
        Assert.AreEqual(PrayerBook.CursesBook, cfgCurses);
        Assert.IsFalse(PrayerBook.TryFromConfigValue(2, out _));

        Assert.AreEqual(ActivePrayerKey.None, default);
        Assert.IsTrue(default(ActivePrayerKey).IsNone);
        Assert.AreEqual(ActivePrayerKey.None, ActivePrayerKey.From(NormalPrayer.None));
        Assert.AreEqual(ActivePrayerKey.None, ActivePrayerKey.From(AncientCurses.None));
        Assert.IsTrue(ActivePrayerKey.TryParse("Piety", out var pietyKey));
        Assert.AreEqual("Piety", pietyKey.Value);
        Assert.IsTrue(ActivePrayerKey.TryParse("SoulSplit", out var soulSplitKey));
        Assert.AreEqual("SoulSplit", soulSplitKey.Value);
        Assert.IsFalse(ActivePrayerKey.TryParse("piety", out _));
        Assert.IsFalse(ActivePrayerKey.TryParse("Unknown", out _));
    }

    [TestMethod]
    public void CreateReadModel_RejectsEmptyMissingDuplicateAndInvalidDefinitions()
    {
        Assert.Throws<InvalidOperationException>(() => ActivePrayerCatalog.CreateReadModel([]));

        var missingStandard = ActivePrayerDefinitionSeeder.CreateDefinitions()
            .Where(d => !(d.PrayerBook == nameof(PrayerBook.StandardBook) && d.SlotIndex == 0))
            .ToArray();
        Assert.Throws<InvalidOperationException>(() => ActivePrayerCatalog.CreateReadModel(missingStandard));

        var missingCurse = ActivePrayerDefinitionSeeder.CreateDefinitions()
            .Where(d => !(d.PrayerBook == nameof(PrayerBook.CursesBook) && d.SlotIndex == 19))
            .ToArray();
        Assert.Throws<InvalidOperationException>(() => ActivePrayerCatalog.CreateReadModel(missingCurse));

        AssertThrowsWithMutation(d => d.Add(Clone(d[0])), "duplicate");
        AssertThrowsWithMutation(d => d[0].PrayerBook = "standardbook", "invalid book casing");
        AssertThrowsWithMutation(d => d[0].PrayerBook = "UnknownBook", "unknown book");
        AssertThrowsWithMutation(d => d[0].SlotIndex = 30, "out-of-range standard slot");
        AssertThrowsWithMutation(d => d[^1].SlotIndex = 20, "out-of-range curse slot");
        AssertThrowsWithMutation(d => d[0].PrayerKey = nameof(NormalPrayer.BurstOfStrength), "mismatched key");
        AssertThrowsWithMutation(d => d[0].PrayerKey = nameof(AncientCurses.Turmoil), "cross-book key");
        AssertThrowsWithMutation(d => d[0].RequiredLevel = 0, "level 0");
        AssertThrowsWithMutation(d => d[0].RequiredLevel = 100, "level 100");
        AssertThrowsWithMutation(d => d[0].BaseDrainIntervalMs = 0, "drain 0");
        AssertThrowsWithMutation(d => d[0].BaseDrainIntervalMs = -10, "negative drain");
        AssertThrowsWithMutation(d => d[0].ActivationBit = 31, "activation bit out of range");
        AssertThrowsWithMutation(d => d[0].ActivationBit = d[1].ActivationBit, "duplicate activation bit");
        AssertThrowsWithMutation(d => d[0].Deactivations.Add(new SkillsActivePrayerDeactivation
        {
            PrayerBook = d[0].PrayerBook,
            SlotIndex = d[0].SlotIndex,
            DeactivatesSlotIndex = 30
        }), "out-of-range deactivation slot");
        AssertThrowsWithMutation(d => d[0].Deactivations.Add(new SkillsActivePrayerDeactivation
        {
            PrayerBook = d[0].PrayerBook,
            SlotIndex = d[0].SlotIndex,
            DeactivatesSlotIndex = d[0].SlotIndex
        }), "self deactivation");
        AssertThrowsWithMutation(d => d[0].Deactivations.Add(new SkillsActivePrayerDeactivation
        {
            PrayerBook = d[0].PrayerBook,
            SlotIndex = d[0].SlotIndex,
            DeactivatesSlotIndex = 5
        }), "duplicate deactivation slot");
    }

    [TestMethod]
    public async Task HotPathLookups_AllocateZeroBytes()
    {
        var repository = Substitute.For<IActivePrayerDefinitionRepository>();
        repository.FindAllAsync(Arg.Any<CancellationToken>())
            .Returns(ActivePrayerDefinitionSeeder.CreateDefinitions());
        await using var provider = new ServiceCollection()
            .AddScoped(_ => repository)
            .BuildServiceProvider();

        var catalog = new ActivePrayerCatalog(provider);
        await catalog.LoadAsync();

        // Warm up JIT.
        _ = catalog.GetDefinition(NormalPrayer.ThickSkin);
        _ = catalog.GetDefinition(AncientCurses.Turmoil);
        _ = catalog.StandardPrayers[0];
        _ = catalog.AncientCurses[19];
        _ = catalog.TryGetStandardPrayer(0, out _);
        _ = catalog.TryGetAncientCurse(19, out _);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var levelSum = 0;
        for (var i = 0; i < 10_000; i++)
        {
            levelSum += catalog.GetDefinition(NormalPrayer.ThickSkin).RequiredLevel;
            levelSum += catalog.GetDefinition(AncientCurses.Turmoil).RequiredLevel;
            var standardPrayers = catalog.StandardPrayers;
            var ancientCurses = catalog.AncientCurses;
            levelSum += standardPrayers[0].RequiredLevel;
            levelSum += ancientCurses[19].RequiredLevel;
            if (catalog.TryGetStandardPrayer(0, out var std) && catalog.TryGetAncientCurse(19, out var curse))
            {
                levelSum += std.SlotIndex;
                levelSum += curse.SlotIndex;
            }
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(10_000 * (1 + 95 + 1 + 95 + 0 + 19), levelSum);
        Assert.AreEqual(0L, allocated);
    }

    private static void AssertThrowsWithMutation(Action<List<SkillsActivePrayerDefinition>> mutate, string scenario)
    {
        var definitions = ActivePrayerDefinitionSeeder.CreateDefinitions().ToList();
        mutate(definitions);
        Assert.Throws<InvalidOperationException>(
            () => ActivePrayerCatalog.CreateReadModel(definitions),
            $"Expected InvalidOperationException for scenario: {scenario}");
    }

    private static SkillsActivePrayerDefinition Clone(SkillsActivePrayerDefinition source) => new()
    {
        PrayerBook = source.PrayerBook,
        SlotIndex = source.SlotIndex,
        PrayerKey = source.PrayerKey,
        RequiredLevel = source.RequiredLevel,
        BaseDrainIntervalMs = source.BaseDrainIntervalMs,
        ActivationBit = source.ActivationBit,
        Deactivations = source.Deactivations.Select(d => new SkillsActivePrayerDeactivation
        {
            PrayerBook = d.PrayerBook,
            SlotIndex = d.SlotIndex,
            DeactivatesSlotIndex = d.DeactivatesSlotIndex
        }).ToList()
    };
}
