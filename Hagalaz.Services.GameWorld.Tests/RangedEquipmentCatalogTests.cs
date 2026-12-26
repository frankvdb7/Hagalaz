using System.Collections.Frozen;
using Hagalaz.Cache.Logic;
using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class RangedEquipmentCatalogTests
{
    private static RangedEquipmentCatalog.ReadModel CreateSeededReadModel() =>
        RangedEquipmentCatalog.CreateReadModel(
            RangedEquipmentDefinitionSeeder.CreateProfiles(),
            RangedEquipmentDefinitionSeeder.CreateAmmoDefinitions());

    private static bool CanFire(RangedEquipmentCatalog.ReadModel model, int weaponId, int ammoId)
    {
        var weapon = model.WeaponsByItemId[weaponId];
        var ammo = model.AmmoByItemId[ammoId];
        return weapon.IsCompatibleWith(ammo);
    }

    [TestMethod]
    public void SeededCatalog_HasExpectedCounts()
    {
        var profiles = RangedEquipmentDefinitionSeeder.CreateProfiles();
        var ammo = RangedEquipmentDefinitionSeeder.CreateAmmoDefinitions();
        var model = RangedEquipmentCatalog.CreateReadModel(profiles, ammo);

        Assert.HasCount(24, profiles);
        Assert.HasCount(104, model.WeaponsByItemId);
        Assert.AreEqual(22, profiles.Sum(profile => profile.Exceptions.Count));
        Assert.HasCount(135, model.AmmoByItemId);
        Assert.HasCount(56, model.Arrows);
        Assert.HasCount(79, model.Bolts);
    }

    [TestMethod]
    public void SeededCatalog_PreservesBowCompatibilityMatrix()
    {
        var model = CreateSeededReadModel();

        // Standard bows and variants
        int[] ironBows = [839, 841];
        int[] steelBows = [843, 845];
        int[] mithrilBows = [847, 849];
        int[] adamantineBows = [851, 13523, 853, 13524, 18331]; // includes maple sighted (18331)
        int[] yewBows = [855, 13525, 857, 13526, 10282, 13542];
        int[] magicAndGodBows = [859, 13527, 861, 13528, 10284, 13543, 18332, 19143, 19145, 19146, 19148, 19149, 19151];
        int[] darkBows = [11235, 13405, 15701, 15702, 15703, 15704];
        int[] ogreBows = [2883, 4827];
        int[] crystalBows = [4212, 4214, 4215, 4216, 4217, 4218, 4219, 4220, 4221, 4222, 4223];
        int[] zaryteBows = [20171, 20173];
        int[] unsupportedBows =
        [
            10280, 13541, 14121,
            16317, 16319, 16321, 16323, 16325, 16327, 16329, 16331, 16333, 16335, 16337,
            16867, 16869, 16871, 16873, 16875, 16877, 16879, 16881, 16883, 16885, 16887,
            16975, 17295, 21332
        ];

        // Training bow
        Assert.IsTrue(CanFire(model, 9705, 9706));
        Assert.IsFalse(CanFire(model, 9705, 882));

        // Tiered standard arrows including poison variants
        foreach (var bow in ironBows)
        {
            Assert.IsTrue(CanFire(model, bow, 882));
            Assert.IsTrue(CanFire(model, bow, 5622)); // bronze (p++)
            Assert.IsTrue(CanFire(model, bow, 884));
            Assert.IsFalse(CanFire(model, bow, 886));
            Assert.IsFalse(CanFire(model, bow, 877)); // cross-kind bolt
        }

        foreach (var bow in steelBows)
        {
            Assert.IsTrue(CanFire(model, bow, 886));
            Assert.IsFalse(CanFire(model, bow, 888));
        }

        foreach (var bow in mithrilBows)
        {
            Assert.IsTrue(CanFire(model, bow, 888));
            Assert.IsFalse(CanFire(model, bow, 890));
        }

        foreach (var bow in adamantineBows)
        {
            Assert.IsTrue(CanFire(model, bow, 890));
            Assert.IsFalse(CanFire(model, bow, 892));
            Assert.IsFalse(CanFire(model, bow, 78));
        }

        foreach (var bow in yewBows)
        {
            Assert.IsTrue(CanFire(model, bow, 892));
            Assert.IsTrue(CanFire(model, bow, 78)); // ice
            Assert.IsFalse(CanFire(model, bow, 11212));
            Assert.IsFalse(CanFire(model, bow, 19152));
        }

        foreach (var bow in magicAndGodBows)
        {
            Assert.IsTrue(CanFire(model, bow, 892));
            Assert.IsTrue(CanFire(model, bow, 78));
            Assert.IsTrue(CanFire(model, bow, 19152));
            Assert.IsTrue(CanFire(model, bow, 19157));
            Assert.IsTrue(CanFire(model, bow, 19162));
            Assert.IsFalse(CanFire(model, bow, 11212));
        }

        foreach (var bow in darkBows)
        {
            Assert.IsTrue(CanFire(model, bow, 11212));
            Assert.IsTrue(CanFire(model, bow, 11229)); // dragon (p++)
            Assert.IsTrue(CanFire(model, bow, 19152));
            Assert.IsTrue(CanFire(model, bow, 19157));
            Assert.IsTrue(CanFire(model, bow, 19162));
            Assert.IsFalse(CanFire(model, bow, 78)); // current behavior: dark bow excludes ice
        }

        foreach (var bow in ogreBows)
        {
            Assert.IsTrue(CanFire(model, bow, 2865));
            Assert.IsTrue(CanFire(model, bow, 2866));
            Assert.IsTrue(CanFire(model, bow, 892)); // rune
            Assert.IsTrue(CanFire(model, bow, 4773)); // brutal bronze
            Assert.IsFalse(CanFire(model, bow, 4788)); // legacy GetArrowType lacked BlackBrutal branch (separate #626 fix)
            Assert.IsTrue(CanFire(model, bow, 4803)); // brutal rune
            Assert.IsFalse(CanFire(model, bow, 11212)); // dragon
        }

        // Fire arrows and broad arrows are unsupported by all current bows
        foreach (var weaponId in model.WeaponsByItemId.Keys)
        {
            Assert.IsFalse(CanFire(model, weaponId, 598), $"Fire arrow unexpectedly allowed for {weaponId}");
            Assert.IsFalse(CanFire(model, weaponId, 11217), $"Dragon fire arrow unexpectedly allowed for {weaponId}");
            Assert.IsFalse(CanFire(model, weaponId, 4160), $"Broad arrow unexpectedly allowed for {weaponId}");
        }

        // Self-ammo bows
        foreach (var bow in crystalBows)
        {
            var profile = model.WeaponsByItemId[bow];
            Assert.IsTrue(profile.UsesSelfAmmunition);
            Assert.AreEqual(RangedAmmoFamily.CrystalBowInfinite, profile.SelfAmmoFamily);
            Assert.IsFalse(CanFire(model, bow, 882));
        }

        foreach (var bow in zaryteBows)
        {
            var profile = model.WeaponsByItemId[bow];
            Assert.IsTrue(profile.UsesSelfAmmunition);
            Assert.AreEqual(RangedAmmoFamily.ZaryteBowInfinite, profile.SelfAmmoFamily);
            Assert.IsFalse(CanFire(model, bow, 882));
        }

        // Bows with no compatible ammo in current behavior
        foreach (var bow in unsupportedBows)
        {
            Assert.IsFalse(model.WeaponsByItemId[bow].UsesSelfAmmunition);
            Assert.IsFalse(CanFire(model, bow, 882), $"Bronze arrow unexpectedly allowed for {bow}");
            Assert.IsFalse(CanFire(model, bow, 9706), $"Training arrow unexpectedly allowed for {bow}");
        }
    }

    [TestMethod]
    public void SeededCatalog_PreservesCrossbowCompatibilityMatrix()
    {
        var model = CreateSeededReadModel();

        // Standard bronze / crossbow / phoenix
        foreach (var xbow in new[] { 837, 767, 11165, 11167, 9174 })
        {
            Assert.IsTrue(CanFire(model, xbow, 877));
            Assert.IsTrue(CanFire(model, xbow, 9236)); // opal (e)
            Assert.IsTrue(CanFire(model, xbow, 881)); // barbed
            Assert.IsFalse(CanFire(model, xbow, 9139)); // blurite
            Assert.IsFalse(CanFire(model, xbow, 882)); // cross-kind arrow
        }

        Assert.IsTrue(CanFire(model, 9176, 9139));
        Assert.IsFalse(CanFire(model, 9176, 9145));

        Assert.IsTrue(CanFire(model, 9177, 9145));
        Assert.IsTrue(CanFire(model, 9177, 9140));
        Assert.IsFalse(CanFire(model, 9177, 9141));

        Assert.IsTrue(CanFire(model, 9179, 9141));
        Assert.IsFalse(CanFire(model, 9179, 13083));

        Assert.IsTrue(CanFire(model, 13081, 13083));
        Assert.IsFalse(CanFire(model, 13081, 9142));

        Assert.IsTrue(CanFire(model, 9181, 9142));
        Assert.IsTrue(CanFire(model, 9181, 9240));
        Assert.IsTrue(CanFire(model, 9181, 9241));
        Assert.IsFalse(CanFire(model, 9181, 9143));

        Assert.IsTrue(CanFire(model, 9183, 9143));
        Assert.IsFalse(CanFire(model, 9183, 9144));

        // Rune and Chaotic crossbows
        foreach (var xbow in new[] { 9185, 13530, 18357, 18358 })
        {
            Assert.IsTrue(CanFire(model, xbow, 9144));
            Assert.IsTrue(CanFire(model, xbow, 9245)); // onyx (e)
            Assert.IsTrue(CanFire(model, xbow, 13480)); // broad-tipped
            Assert.IsFalse(CanFire(model, xbow, 8882)); // bone
            Assert.IsFalse(CanFire(model, xbow, 4740)); // bolt rack
        }

        // Dorgeshuun
        Assert.IsTrue(CanFire(model, 8880, 9140));
        Assert.IsTrue(CanFire(model, 8880, 8882));
        Assert.IsFalse(CanFire(model, 8880, 9141));

        // Zanik's
        Assert.IsTrue(CanFire(model, 14684, 9143));
        Assert.IsTrue(CanFire(model, 14684, 8882));
        Assert.IsFalse(CanFire(model, 14684, 9144));

        // Hunters'
        Assert.IsTrue(CanFire(model, 10156, 10158));
        Assert.IsTrue(CanFire(model, 10156, 10159));
        Assert.IsFalse(CanFire(model, 10156, 877));

        // Karil's variants
        foreach (var xbow in new[] { 4734, 4934, 4935, 4936, 4937, 4938 })
        {
            Assert.IsTrue(CanFire(model, xbow, 4740));
            Assert.IsFalse(CanFire(model, xbow, 9144));
        }

        // Mithril grapple and all bane bolt families are unsupported by all current crossbows
        int[] unsupportedBolts = [9419, 21675, 21701, 21670, 21687, 21660, 21680, 21665, 21694];
        foreach (var weaponId in model.WeaponsByItemId.Keys)
        {
            foreach (var boltId in unsupportedBolts)
            {
                Assert.IsFalse(CanFire(model, weaponId, boltId), $"Bolt {boltId} unexpectedly allowed for {weaponId}");
            }
        }
    }

    [TestMethod]
    public void SeededCatalog_PreservesAllBaseActivationChances()
    {
        var model = CreateSeededReadModel();
        var expected = new (int ItemId, double Chance)[]
        {
            (9236, 0.09), // Opal
            (9237, 0.00), // Jade (disabled)
            (9238, 0.10), // Pearl
            (9239, 0.11), // Topaz
            (9240, 0.90), // Sapphire
            (9241, 0.40), // Emerald
            (9242, 0.15), // Ruby
            (9243, 0.12), // Diamond
            (9244, 0.10), // Dragon
            (9245, 0.70), // Onyx
            (4740, 0.20)  // Bolt rack
        };

        foreach (var (itemId, chance) in expected)
        {
            Assert.AreEqual(chance, model.AmmoByItemId[itemId].ActivationChance, $"Activation chance mismatch for {itemId}");
        }

        var nonProcAmmo = model.AmmoByItemId.Values.Where(ammo => expected.All(row => row.ItemId != ammo.ItemId));
        Assert.IsTrue(nonProcAmmo.All(ammo => ammo.ActivationChance is null));
    }

    [TestMethod]
    public void CreateReadModel_RejectsEmptySets()
    {
        var profiles = RangedEquipmentDefinitionSeeder.CreateProfiles();
        var ammo = RangedEquipmentDefinitionSeeder.CreateAmmoDefinitions();

        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([], ammo));
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel(profiles, []));
    }

    [TestMethod]
    public void CreateReadModel_RejectsInvalidAmmoDefinitions()
    {
        static CombatRangedCompatibilityProfile ValidProfile() => new()
        {
            ProfileId = 1,
            Name = "bow",
            WeaponKind = RangedWeaponKind.Bow.Value,
            MaxStandardTier = 1,
            Weapons = [new CombatRangedCompatibilityProfileWeapon { WeaponItemId = 841, ProfileId = 1 }]
        };

        static CombatRangedAmmoDefinition ValidArrow() => new()
        {
            ItemId = 882,
            AmmoKind = RangedAmmoKind.Arrow.Value,
            Family = RangedAmmoFamily.BronzeArrow.Value,
            StandardTier = 1
        };

        // Item ID 0
        var zeroId = ValidArrow();
        zeroId.ItemId = 0;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [zeroId]));

        // Duplicate item ID
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [ValidArrow(), ValidArrow()]));

        // Invalid ammo kind
        var badKind = ValidArrow();
        badKind.AmmoKind = "Unknown";
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [badKind]));

        // Invalid family (None / empty)
        var noneFamily = ValidArrow();
        noneFamily.Family = RangedAmmoFamily.None.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [noneFamily]));

        // Self-ammo family in ammo table
        var selfFamily = ValidArrow();
        selfFamily.Family = RangedAmmoFamily.CrystalBowInfinite.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [selfFamily]));

        // Family kind mismatch
        var mismatch = ValidArrow();
        mismatch.Family = RangedAmmoFamily.BronzeBolt.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [mismatch]));

        // Standard tier 0
        var zeroTier = ValidArrow();
        zeroTier.StandardTier = 0;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [zeroTier]));

        // Conflicting family tier
        var otherTier = ValidArrow();
        otherTier.ItemId = 883;
        otherTier.StandardTier = 2;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [ValidArrow(), otherTier]));

        // Out-of-range activation chance
        var negativeChance = ValidArrow();
        negativeChance.ActivationChance = -0.01m;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [negativeChance]));

        var overChance = ValidArrow();
        overChance.ActivationChance = 1.01m;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile()], [overChance]));
    }

    [TestMethod]
    public void CreateReadModel_RejectsInvalidProfiles()
    {
        var arrow = new CombatRangedAmmoDefinition
        {
            ItemId = 882,
            AmmoKind = RangedAmmoKind.Arrow.Value,
            Family = RangedAmmoFamily.BronzeArrow.Value,
            StandardTier = 1
        };

        static CombatRangedCompatibilityProfile ValidProfile(int id = 1, string name = "bow", ushort weaponId = 841) => new()
        {
            ProfileId = id,
            Name = name,
            WeaponKind = RangedWeaponKind.Bow.Value,
            MaxStandardTier = 1,
            Weapons = [new CombatRangedCompatibilityProfileWeapon { WeaponItemId = weaponId, ProfileId = id }]
        };

        // Non-positive profile ID
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(0)], [arrow]));

        // Duplicate profile ID
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(1, "a", 841), ValidProfile(1, "b", 839)], [arrow]));

        // Empty name
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(1, " ")], [arrow]));

        // Duplicate name (case-insensitive)
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(1, "Bow", 841), ValidProfile(2, "bow", 839)], [arrow]));

        // Invalid weapon kind
        var badWeaponKind = ValidProfile();
        badWeaponKind.WeaponKind = "Unknown";
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([badWeaponKind], [arrow]));

        // MaxStandardTier 0
        var zeroMaxTier = ValidProfile();
        zeroMaxTier.MaxStandardTier = 0;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([zeroMaxTier], [arrow]));

        // Self-ammo on crossbow
        var selfCrossbow = ValidProfile();
        selfCrossbow.WeaponKind = RangedWeaponKind.Crossbow.Value;
        selfCrossbow.MaxStandardTier = null;
        selfCrossbow.SelfAmmoFamily = RangedAmmoFamily.CrystalBowInfinite.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([selfCrossbow], [arrow]));

        // Self-ammo with non-self family
        var badSelfFamily = ValidProfile();
        badSelfFamily.MaxStandardTier = null;
        badSelfFamily.SelfAmmoFamily = RangedAmmoFamily.BronzeArrow.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([badSelfFamily], [arrow]));

        // Self-ammo combined with MaxStandardTier
        var selfWithTier = ValidProfile();
        selfWithTier.SelfAmmoFamily = RangedAmmoFamily.CrystalBowInfinite.Value;
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([selfWithTier], [arrow]));

        // Self-ammo combined with exceptions
        var selfWithException = ValidProfile();
        selfWithException.MaxStandardTier = null;
        selfWithException.SelfAmmoFamily = RangedAmmoFamily.CrystalBowInfinite.Value;
        selfWithException.Exceptions.Add(new CombatRangedCompatibilityProfileException { ProfileId = 1, AmmoFamily = RangedAmmoFamily.BronzeArrow.Value });
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([selfWithException], [arrow]));

        // Weapon item ID 0
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(1, "bow", 0)], [arrow]));

        // Duplicate weapon mapping across profiles
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([ValidProfile(1, "a", 841), ValidProfile(2, "b", 841)], [arrow]));

        // Exception kind mismatch
        var badExceptionKind = ValidProfile();
        badExceptionKind.Exceptions.Add(new CombatRangedCompatibilityProfileException { ProfileId = 1, AmmoFamily = RangedAmmoFamily.BoneBolt.Value });
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([badExceptionKind], [arrow]));

        // Duplicate exception family
        var duplicateException = ValidProfile();
        duplicateException.Exceptions.Add(new CombatRangedCompatibilityProfileException { ProfileId = 1, AmmoFamily = RangedAmmoFamily.BronzeArrow.Value });
        duplicateException.Exceptions.Add(new CombatRangedCompatibilityProfileException { ProfileId = 1, AmmoFamily = RangedAmmoFamily.BronzeArrow.Value });
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([duplicateException], [arrow]));

        // Dangling exception family (no loaded ammo)
        var danglingException = ValidProfile();
        danglingException.Exceptions.Add(new CombatRangedCompatibilityProfileException { ProfileId = 1, AmmoFamily = RangedAmmoFamily.IceArrow.Value });
        Assert.Throws<InvalidOperationException>(() => RangedEquipmentCatalog.CreateReadModel([danglingException], [arrow]));
    }

    [TestMethod]
    public void ValueObjects_SupportOrdinalParsingDefaultNoneAndDomainProperties()
    {
        Assert.AreEqual(RangedAmmoFamily.None, default);
        Assert.IsTrue(default(RangedAmmoFamily).IsNone);
        Assert.AreEqual(string.Empty, default(RangedAmmoFamily).Value);
        Assert.IsFalse(RangedAmmoFamily.TryParse(null, out _));
        Assert.IsFalse(RangedAmmoFamily.TryParse(string.Empty, out _));
        Assert.IsFalse(RangedAmmoFamily.TryParse("bronzeArrow", out _));
        Assert.IsTrue(RangedAmmoFamily.TryParse("CrystalBowInfinite", out var crystal));
        Assert.AreEqual(RangedAmmoFamily.CrystalBowInfinite, crystal);
        Assert.IsTrue(crystal.IsSelfAmmunition);
        Assert.IsFalse(crystal.IsFireArrow);
        Assert.AreEqual(RangedAmmoKind.Arrow, crystal.AmmoKind);

        Assert.IsTrue(RangedAmmoFamily.FireDragonArrow.IsFireArrow);
        Assert.AreEqual(RangedAmmoKind.Bolt, RangedAmmoFamily.BoltRack.AmmoKind);
        Assert.IsNull(RangedAmmoFamily.None.AmmoKind);

        Assert.AreEqual(RangedAmmoKind.Arrow, RangedWeaponKind.Bow.CompatibleAmmoKind);
        Assert.AreEqual(RangedAmmoKind.Bolt, RangedWeaponKind.Crossbow.CompatibleAmmoKind);
        Assert.Throws<InvalidOperationException>(() => _ = default(RangedWeaponKind).CompatibleAmmoKind);
        Assert.IsTrue(RangedWeaponKind.TryParse("Bow", out var bow));
        Assert.AreEqual(RangedWeaponKind.Bow, bow);
        Assert.IsFalse(RangedWeaponKind.TryParse("bow", out _));
        Assert.IsTrue(RangedAmmoKind.TryParse("Bolt", out var bolt));
        Assert.AreEqual(RangedAmmoKind.Bolt, bolt);
        Assert.IsFalse(RangedAmmoKind.TryParse("bolt", out _));
    }

    [TestMethod]
    public void EquipmentStore_PopulatesRangedMetadataWithoutLegacyEquipmentRow()
    {
        var weaponProfile = new RangedWeaponCompatibilityDto(
            7,
            "bow_magic_and_god",
            RangedWeaponKind.Bow,
            6,
            null,
            FrozenSet.ToFrozenSet([RangedAmmoFamily.IceArrow]));
        var ammoDefinition = new RangedAmmoDefinitionDto
        {
            ItemId = 9242,
            Kind = RangedAmmoKind.Bolt,
            Family = RangedAmmoFamily.AdamantineBolt,
            StandardTier = 7,
            ActivationChance = 0.15
        };

        var catalog = Substitute.For<IRangedEquipmentCatalog>();
        catalog.FindWeaponCompatibility(861).Returns(weaponProfile);
        catalog.FindAmmoDefinition(9242).Returns(ammoDefinition);

        var itemService = Substitute.For<IItemService>();
        var bowItem = Substitute.For<IItemDefinition>();
        bowItem.EquipSlot.Returns((sbyte)EquipmentSlot.Weapon);
        bowItem.EquipType.Returns((sbyte)EquipmentType.TwoHanded);
        bowItem.ExtraData.Returns(new Dictionary<int, object>
        {
            [ItemConstants.AttackSpeed] = 4,
            [ItemConstants.HasSpecialBar] = 1
        });
        itemService.FindItemDefinitionById(861).Returns(bowItem);

        var boltItem = Substitute.For<IItemDefinition>();
        boltItem.EquipSlot.Returns((sbyte)EquipmentSlot.Arrow);
        boltItem.EquipType.Returns((sbyte)EquipmentType.Normal);
        itemService.FindItemDefinitionById(9242).Returns(boltItem);

        var services = new ServiceCollection()
            .AddScoped(_ => itemService)
            .BuildServiceProvider();

        // Intentionally do not call EquipmentStore.LoadAsync so _databaseEquipment stays empty.
        var store = new EquipmentStore(services, catalog);

        var loadedBow = store.GetOrAdd(861);
        Assert.AreSame(weaponProfile, loadedBow.RangedWeaponCompatibility);
        Assert.IsNull(loadedBow.RangedAmmoDefinition);
        Assert.AreEqual(EquipmentSlot.Weapon, loadedBow.Slot);
        Assert.AreEqual(4, loadedBow.AttackSpeed);
        Assert.IsTrue(loadedBow.SpecialWeapon);

        var loadedBolt = store.GetOrAdd(9242);
        Assert.IsNull(loadedBolt.RangedWeaponCompatibility);
        Assert.AreSame(ammoDefinition, loadedBolt.RangedAmmoDefinition);
        Assert.AreEqual(EquipmentSlot.Arrow, loadedBolt.Slot);
    }

    [TestMethod]
    public void HotPathCompatibilityChecks_AllocateZeroBytes()
    {
        var model = CreateSeededReadModel();
        var weapon = model.WeaponsByItemId[861];
        var ammo = model.AmmoByItemId[19152];

        // Warm up JIT and static initialization.
        Assert.IsTrue(weapon.IsCompatibleWith(ammo));
        _ = model.WeaponsByItemId.GetValueOrDefault(861);
        _ = model.AmmoByItemId.GetValueOrDefault(19152);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var compatibleCount = 0;
        for (var i = 0; i < 10_000; i++)
        {
            var resolvedWeapon = model.WeaponsByItemId.GetValueOrDefault(861)!;
            var resolvedAmmo = model.AmmoByItemId.GetValueOrDefault(19152)!;
            if (resolvedWeapon.IsCompatibleWith(resolvedAmmo))
            {
                compatibleCount++;
            }
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.AreEqual(10_000, compatibleCount);
        Assert.AreEqual(0L, allocated);
    }
}
