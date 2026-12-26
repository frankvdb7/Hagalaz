using System.Collections.Frozen;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Logic.Random;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Equipment.Arrows;
using Hagalaz.Game.Scripts.Skills.Combat.Ranged;
using Hagalaz.Game.Scripts.Skills.Combat.Ranged.Bows;
using Hagalaz.Game.Scripts.Skills.Combat.Ranged.Crossbows;
using Hagalaz.Services.GameWorld.Factories;
using Hagalaz.Services.GameWorld.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Combat.Ranged;

[TestClass]
public sealed class RangedCombatDefinitionsTests
{
    private static RangedWeaponCompatibilityDto BowProfile(
        byte? maxTier = null,
        RangedAmmoFamily? selfAmmo = null,
        params RangedAmmoFamily[] exceptions) =>
        new(1, "test_bow", RangedWeaponKind.Bow, maxTier, selfAmmo, exceptions.ToFrozenSet());

    private static RangedWeaponCompatibilityDto CrossbowProfile(
        byte? maxTier = null,
        params RangedAmmoFamily[] exceptions) =>
        new(2, "test_crossbow", RangedWeaponKind.Crossbow, maxTier, null, exceptions.ToFrozenSet());

    private static RangedAmmoDefinitionDto ArrowDef(int id, RangedAmmoFamily family, byte? tier = null) =>
        new() { ItemId = id, Kind = RangedAmmoKind.Arrow, Family = family, StandardTier = tier };

    private static RangedAmmoDefinitionDto BoltDef(int id, RangedAmmoFamily family, byte? tier = null, double? activationChance = null) =>
        new() { ItemId = id, Kind = RangedAmmoKind.Bolt, Family = family, StandardTier = tier, ActivationChance = activationChance };

    [TestMethod]
    public async Task Factories_RegisterArrowsAndBoltsWhileExcludingMithrilGrapple()
    {
        var catalog = Substitute.For<IRangedEquipmentCatalog>();
        catalog.FindAmmoByKind(RangedAmmoKind.Arrow).Returns(
        [
            ArrowDef(882, RangedAmmoFamily.BronzeArrow, 1),
            ArrowDef(11212, RangedAmmoFamily.DragonArrow, 7)
        ]);
        catalog.FindAmmoByKind(RangedAmmoKind.Bolt).Returns(
        [
            BoltDef(877, RangedAmmoFamily.BronzeBolt, 1),
            BoltDef(9419, RangedAmmoFamily.MithrilGrapple),
            BoltDef(9242, RangedAmmoFamily.AdamantineBolt, 7, 0.15)
        ]);

        var arrows = await new ArrowEquipmentScriptFactory(catalog).GetScripts().ToListAsync();
        var bolts = await new BoltEquipmentScriptFactory(catalog).GetScripts().ToListAsync();

        CollectionAssert.AreEqual(new[] { (882, typeof(Arrows)), (11212, typeof(Arrows)) }, arrows);
        CollectionAssert.AreEqual(new[] { (877, typeof(Bolts)), (9242, typeof(Bolts)) }, bolts);
    }

    [TestMethod]
    public async Task EquipmentScriptProvider_HasNoCollisionOnMithrilGrapple()
    {
        var catalog = Substitute.For<IRangedEquipmentCatalog>();
        catalog.FindAmmoByKind(RangedAmmoKind.Arrow).Returns([ArrowDef(882, RangedAmmoFamily.BronzeArrow, 1)]);
        catalog.FindAmmoByKind(RangedAmmoKind.Bolt).Returns(
        [
            BoltDef(877, RangedAmmoFamily.BronzeBolt, 1),
            BoltDef(9419, RangedAmmoFamily.MithrilGrapple)
        ]);

        var services = new ServiceCollection();
        new Startup().Configure(services);
        services.AddSingleton(catalog);
        services.AddSingleton<IServiceDescriptorProvider>(new ServiceDescriptorProvider(services));
        services.AddScoped<EquipmentScriptMetaDataFactory>();
        services.AddSingleton(Substitute.For<IProjectileBuilder>());
        services.AddSingleton(Substitute.For<IRandomProvider>());

        await using var provider = services.BuildServiceProvider();
        var factoryResults = new Dictionary<int, List<Type>>();
        using (var scope = provider.CreateScope())
        {
            IEquipmentScriptFactory[] factories =
            [
                scope.ServiceProvider.GetRequiredService<EquipmentScriptMetaDataFactory>(),
                new ArrowEquipmentScriptFactory(catalog),
                new BoltEquipmentScriptFactory(catalog)
            ];
            foreach (var factory in factories)
            {
                await foreach (var (itemId, scriptType) in factory.GetScripts(CancellationToken.None))
                {
                    if (!factoryResults.TryGetValue(itemId, out var list))
                    {
                        factoryResults[itemId] = list = [];
                    }

                    list.Add(scriptType);
                }
            }
        }

        CollectionAssert.AreEqual(new[] { typeof(Arrows) }, factoryResults[882]);
        CollectionAssert.AreEqual(new[] { typeof(Bolts) }, factoryResults[877]);
        CollectionAssert.AreEqual(new[] { typeof(MithGrapple) }, factoryResults[9419]);
        Assert.IsNotNull(NullLogger<EquipmentScriptProvider>.Instance);
    }

    [TestMethod]
    public void ArrowsScript_TogglesDragonArrowStateByFamily()
    {
        var script = new Arrows();
        var character = Substitute.For<ICharacter>();
        var addedStates = new List<IState>();
        character.When(c => c.AddState(Arg.Any<IState>())).Do(call => addedStates.Add((IState)call[0]!));

        var bronze = Item(882, ammoDef: ArrowDef(882, RangedAmmoFamily.BronzeArrow, 1));
        var dragon = Item(11229, ammoDef: ArrowDef(11229, RangedAmmoFamily.DragonArrow, 7));

        script.OnEquipped(bronze, character);
        Assert.IsFalse(addedStates.Any(state => state is DragonArrowsEquippedState));
        Assert.HasCount(1, addedStates.OfType<ArrowsEquippedState>());

        addedStates.Clear();
        script.OnEquipped(dragon, character);
        Assert.HasCount(1, addedStates.OfType<DragonArrowsEquippedState>());
        Assert.HasCount(1, addedStates.OfType<ArrowsEquippedState>());

        script.OnUnequipped(dragon, character);
        character.Received(1).RemoveState<DragonArrowsEquippedState>();
        character.Received(1).RemoveState<ArrowsEquippedState>();
    }

    [TestMethod]
    public void HasSuitableBowAmmo_EnforcesQuiverAndCompatibilityRules()
    {
        // Empty quiver
        var empty = new RangedWorld(Item(861, weaponCompat: BowProfile(6, null, RangedAmmoFamily.IceArrow)), null);
        Assert.IsFalse(Ammo.HasSuitableBowAmmo(empty.Attacker));
        empty.Attacker.Received(1).SendChatMessage("There's no ammo left in your quiver.");

        // Insufficient count
        var low = new RangedWorld(
            Item(11235, weaponCompat: BowProfile(7)),
            Item(11212, count: 1, ammoDef: ArrowDef(11212, RangedAmmoFamily.DragonArrow, 7)));
        Assert.IsFalse(Ammo.HasSuitableBowAmmo(low.Attacker, 2));
        low.Attacker.Received(1).SendChatMessage("There's not enough ammo left in your quiver.");

        // Non-bow weapon returns false silently
        var nonBow = new RangedWorld(
            Item(9185, weaponCompat: CrossbowProfile(8)),
            Item(882, count: 5, ammoDef: ArrowDef(882, RangedAmmoFamily.BronzeArrow, 1)));
        Assert.IsFalse(Ammo.HasSuitableBowAmmo(nonBow.Attacker));
        nonBow.Attacker.DidNotReceive().SendChatMessage(Arg.Any<string>());

        // Incompatible arrow sends message
        var incompatible = new RangedWorld(
            Item(11235, weaponCompat: BowProfile(7, null, RangedAmmoFamily.SaradominArrow)),
            Item(78, count: 5, ammoDef: ArrowDef(78, RangedAmmoFamily.IceArrow)));
        Assert.IsFalse(Ammo.HasSuitableBowAmmo(incompatible.Attacker));
        incompatible.Attacker.Received(1).SendChatMessage("This ammo is not suitable with your weapon.");

        // Training bow accepts training arrow
        var training = new RangedWorld(
            Item(9705, weaponCompat: BowProfile(null, null, RangedAmmoFamily.TrainingArrow)),
            Item(9706, count: 5, ammoDef: ArrowDef(9706, RangedAmmoFamily.TrainingArrow)));
        Assert.IsTrue(Ammo.HasSuitableBowAmmo(training.Attacker));

        // Ogre bow accepts brutal rune arrow and preserves legacy rejection of black brutal (4788)
        var ogre = new RangedWorld(
            Item(4827, weaponCompat: BowProfile(6, null, RangedAmmoFamily.BrutalRuneArrow)),
            Item(4803, count: 5, ammoDef: ArrowDef(4803, RangedAmmoFamily.BrutalRuneArrow)));
        Assert.IsTrue(Ammo.HasSuitableBowAmmo(ogre.Attacker));

        var ogreBlackBrutal = new RangedWorld(
            Item(4827, weaponCompat: BowProfile(6, null, RangedAmmoFamily.BrutalRuneArrow)),
            Item(4788, count: 5, ammoDef: ArrowDef(4788, RangedAmmoFamily.BrutalBlackArrow)));
        Assert.IsFalse(Ammo.HasSuitableBowAmmo(ogreBlackBrutal.Attacker));
        ogreBlackBrutal.Attacker.Received(1).SendChatMessage("This ammo is not suitable with your weapon.");
    }

    [TestMethod]
    public void StandardBow_SelfAmmoFiresWithoutConsumingQuiverAndNormalBowConsumesAmmo()
    {
        var crystalWeapon = Item(4214, weaponCompat: BowProfile(selfAmmo: RangedAmmoFamily.CrystalBowInfinite));
        var crystalWorld = new RangedWorld(crystalWeapon, null);
        var crystalScript = new StandardBow(crystalWorld.Projectiles);

        crystalScript.PerformStandardAttack(crystalWeapon, crystalWorld.Attacker, crystalWorld.Victim);

        crystalWorld.Attacker.Received(1).QueueGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 250));
        Assert.AreEqual(249, crystalWorld.ProjectileGraphic);
        crystalWorld.Equipment.DidNotReceive().RemoveEquippedItem(Arg.Any<IItem>(), Arg.Any<EquipmentSlot>());

        var zaryteWeapon = Item(20171, weaponCompat: BowProfile(selfAmmo: RangedAmmoFamily.ZaryteBowInfinite));
        var zaryteWorld = new RangedWorld(zaryteWeapon, null);
        new StandardBow(zaryteWorld.Projectiles).PerformStandardAttack(zaryteWeapon, zaryteWorld.Attacker, zaryteWorld.Victim);
        zaryteWorld.Attacker.Received(1).QueueGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 2962));
        Assert.AreEqual(1066, zaryteWorld.ProjectileGraphic);

        var normalWeapon = Item(857, weaponCompat: BowProfile(6, null, RangedAmmoFamily.IceArrow));
        var runeArrow = Item(892, count: 10, ammoDef: ArrowDef(892, RangedAmmoFamily.RuneArrow, 6));
        var normalWorld = new RangedWorld(normalWeapon, runeArrow);
        new StandardBow(normalWorld.Projectiles).PerformStandardAttack(normalWeapon, normalWorld.Attacker, normalWorld.Victim);
        normalWorld.Equipment.Received(1).RemoveEquippedItem(Arg.Is<IItem>(i => i != null && i.Id == 892 && i.Count == 1), EquipmentSlot.Arrow);
    }

    [TestMethod]
    public void DarkBow_SpecialUsesDragonProjectileAndMinHit()
    {
        var darkBow = Item(11235, weaponCompat: BowProfile(7));
        var dragonArrow = Item(11212, count: 2, ammoDef: ArrowDef(11212, RangedAmmoFamily.DragonArrow, 7));
        var world = new RangedWorld(darkBow, dragonArrow);
        ((ICharacterCombat)world.Combat).GetRangedDamage(world.Victim, true).Returns(10);
        ((ICharacterCombat)world.Combat).GetRangedMaxHit(world.Victim, false).Returns(500);

        new DarkBow(world.Projectiles).PerformSpecialAttack(darkBow, world.Attacker, world.Victim);

        Assert.AreEqual(1099, world.ProjectileGraphic);
        Assert.HasCount(2, world.Attacks);
        Assert.AreEqual(80, world.Attacks[0].Damage);
        Assert.AreEqual(480, world.Attacks[0].MaxDamage);
    }

    [TestMethod]
    [DataRow(9236, 0.09, 0.09, true)]
    [DataRow(9236, 0.09, 0.090001, false)]
    [DataRow(9242, 0.15, 0.15, true)]
    [DataRow(9242, 0.15, 0.150001, false)]
    [DataRow(9245, 0.70, 0.70, true)]
    [DataRow(9245, 0.70, 0.700001, false)]
    [DataRow(9240, 0.90, 0.90, true)]
    [DataRow(9240, 0.90, 0.900001, false)]
    [DataRow(4740, 0.20, 0.20, true)]
    [DataRow(4740, 0.20, 0.200001, false)]
    public void CrossbowLogicService_EvaluatesActivationChanceBoundariesDeterministically(
        int boltId, double chance, double roll, bool expectedSpecial)
    {
        var isBoltRack = boltId == 4740;
        var weapon = Item(isBoltRack ? 4734 : 9185,
            weaponCompat: isBoltRack ? CrossbowProfile(null, RangedAmmoFamily.BoltRack) : CrossbowProfile(8));
        var bolt = Item(boltId, count: 5,
            ammoDef: BoltDef(boltId, isBoltRack ? RangedAmmoFamily.BoltRack : RangedAmmoFamily.RuniteBolt, isBoltRack ? null : (byte)8, chance));

        var world = new RangedWorld(weapon, bolt);
        var rng = Substitute.For<IRandomProvider>();
        rng.NextDouble().Returns(roll);

        var service = new CrossbowLogicService(world.Projectiles, rng);
        service.PerformCrossbowAttack(weapon, world.Attacker, world.Victim);

        Assert.AreEqual(expectedSpecial, world.RegisteredResultHandler is not null);
        rng.Received(1).NextDouble();
    }

    [TestMethod]
    public void CrossbowLogicService_DisabledAndNonEnchantedBoltsSkipRng()
    {
        var weapon = Item(9185, weaponCompat: CrossbowProfile(8));
        var jade = Item(9237, count: 5, ammoDef: BoltDef(9237, RangedAmmoFamily.BluriteBolt, 2, 0.0));
        var world = new RangedWorld(weapon, jade);
        var rng = Substitute.For<IRandomProvider>();

        var service = new CrossbowLogicService(world.Projectiles, rng);
        service.PerformCrossbowAttack(weapon, world.Attacker, world.Victim);

        Assert.IsNull(world.RegisteredResultHandler);
        rng.DidNotReceive().NextDouble();

        var plain = Item(9144, count: 5, ammoDef: BoltDef(9144, RangedAmmoFamily.RuniteBolt, 8, null));
        var plainWorld = new RangedWorld(weapon, plain);
        new CrossbowLogicService(plainWorld.Projectiles, rng).PerformCrossbowAttack(weapon, plainWorld.Attacker, plainWorld.Victim);

        Assert.IsNull(plainWorld.RegisteredResultHandler);
        rng.DidNotReceive().NextDouble();
    }

    [TestMethod]
    public void CrossbowLogicService_AppliesRepresentativeSpecialEffectsAndImmunity()
    {
        var rng = Substitute.For<IRandomProvider>();
        rng.NextDouble().Returns(0.0);

        // Opal graphic 749
        var opalWeapon = Item(9174, weaponCompat: CrossbowProfile(1));
        var opalBolt = Item(9236, count: 5, ammoDef: BoltDef(9236, RangedAmmoFamily.BronzeBolt, 1, 0.09));
        var opalWorld = new RangedWorld(opalWeapon, opalBolt);
        new CrossbowLogicService(opalWorld.Projectiles, rng).PerformCrossbowAttack(opalWeapon, opalWorld.Attacker, opalWorld.Victim);
        opalWorld.RegisteredResultHandler!(new AttackResult { Damage = (true, 100), DamageLifePoints = (true, 100) });
        opalWorld.Victim.Received(1).QueueGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 749));

        // Onyx heals 25% and queues graphic 753
        var onyxWeapon = Item(9185, weaponCompat: CrossbowProfile(8));
        var onyxBolt = Item(9245, count: 5, ammoDef: BoltDef(9245, RangedAmmoFamily.RuniteBolt, 8, 0.70));
        var onyxWorld = new RangedWorld(onyxWeapon, onyxBolt);
        new CrossbowLogicService(onyxWorld.Projectiles, rng).PerformCrossbowAttack(onyxWeapon, onyxWorld.Attacker, onyxWorld.Victim);
        onyxWorld.RegisteredResultHandler!(new AttackResult { Damage = (true, 200), DamageLifePoints = (true, 200) });
        onyxWorld.Attacker.Statistics.Received(1).HealLifePoints(50);
        onyxWorld.Victim.Received(1).QueueGraphic(Arg.Is<IGraphic>(g => g != null && g.Id == 753));

        // Dragon bolt blocked by NpcTypeDragonState
        var dragonBolt = Item(9244, count: 5, ammoDef: BoltDef(9244, RangedAmmoFamily.RuniteBolt, 8, 0.10));
        var dragonWorld = new RangedWorld(onyxWeapon, dragonBolt);
        dragonWorld.Victim.HasState<NpcTypeDragonState>().Returns(true);
        new CrossbowLogicService(dragonWorld.Projectiles, rng).PerformCrossbowAttack(onyxWeapon, dragonWorld.Attacker, dragonWorld.Victim);
        dragonWorld.RegisteredResultHandler!(new AttackResult { Damage = (true, 200), DamageLifePoints = (true, 200) });
        dragonWorld.Victim.DidNotReceive().QueueGraphic(Arg.Any<IGraphic>());
    }

    private static IItem Item(
        int id,
        int count = 1,
        RangedWeaponCompatibilityDto? weaponCompat = null,
        RangedAmmoDefinitionDto? ammoDef = null)
    {
        var definition = Substitute.For<IEquipmentDefinition>();
        definition.RangedWeaponCompatibility.Returns(weaponCompat);
        definition.RangedAmmoDefinition.Returns(ammoDef);

        var item = Substitute.For<IItem>();
        item.Id.Returns(id);
        item.Count.Returns(count);
        item.EquipmentDefinition.Returns(definition);
        item.EquipmentScript.Returns(Substitute.For<IEquipmentScript>());
        item.Clone().Returns(_ => Item(id, count, weaponCompat, ammoDef));
        return item;
    }

    private sealed class RangedWorld
    {
        public ICharacter Attacker { get; } = Substitute.For<ICharacter>();
        public ICreature Victim { get; } = Substitute.For<ICreature>();
        public IEquipmentContainer Equipment { get; } = Substitute.For<IEquipmentContainer>();
        public ICreatureCombat Combat { get; } = Substitute.For<ICreatureCombat, ICharacterCombat>();
        public IProjectileBuilder Projectiles { get; } = Substitute.For<IProjectileBuilder>();
        public List<AttackParams> Attacks { get; } = [];
        public Action<AttackResult>? RegisteredResultHandler { get; private set; }
        public int ProjectileGraphic { get; private set; } = -1;

        public RangedWorld(IItem? weapon, IItem? ammo)
        {
            Equipment[EquipmentSlot.Weapon].Returns(weapon);
            Equipment[EquipmentSlot.Arrow].Returns(ammo);
            if (ammo is not null)
            {
                Equipment.GetInstanceSlot(ammo).Returns(EquipmentSlot.Arrow);
            }

            Attacker.Equipment.Returns(Equipment);
            Attacker.Location.Returns(Location.Create(10, 10));
            Victim.Location.Returns(Location.Create(12, 10));

            var handle = Substitute.For<IRsTaskHandle<AttackResult>>();
            handle.When(h => h.RegisterResultHandler(Arg.Any<Action<AttackResult>>()))
                .Do(call => RegisteredResultHandler = call.Arg<Action<AttackResult>>());

            Combat.PerformAttack(Arg.Do<AttackParams>(Attacks.Add)).Returns(handle);
            Attacker.Combat.Returns(Combat);

            var recorder = Substitute.For(
                [typeof(IProjectileId), typeof(IProjectileFrom), typeof(IProjectileTo), typeof(IProjectileDuration), typeof(IProjectileOptional)],
                []);
            var optional = (IProjectileOptional)recorder;
            ((IProjectileId)recorder).WithGraphicId(Arg.Do<int>(id => ProjectileGraphic = id)).Returns((IProjectileFrom)recorder);
            ((IProjectileFrom)recorder).FromCreature(Arg.Any<ICreature>()).Returns((IProjectileTo)recorder);
            ((IProjectileTo)recorder).ToCreature(Arg.Any<ICreature>()).Returns((IProjectileDuration)recorder);
            ((IProjectileDuration)recorder).WithDuration(Arg.Any<int>()).Returns(optional);
            optional.WithDelay(Arg.Any<int>()).Returns(optional);
            optional.WithSlope(Arg.Any<int>()).Returns(optional);
            optional.WithAngle(Arg.Any<int>()).Returns(optional);
            optional.WithFromHeight(Arg.Any<int>()).Returns(optional);
            optional.WithToHeight(Arg.Any<int>()).Returns(optional);
            Projectiles.Create().Returns((IProjectileId)recorder);
        }
    }
}
