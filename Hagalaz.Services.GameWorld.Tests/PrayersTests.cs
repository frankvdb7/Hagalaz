using Hagalaz.Configuration;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Builders.Animation;
using Hagalaz.Game.Abstractions.Builders.Graphic;
using Hagalaz.Game.Abstractions.Data;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Model.Creatures;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class PrayersTests
{
    private sealed class PrayerTestRig
    {
        public ICharacter Character { get; }
        public ICharacterStatistics Statistics { get; }
        public ICharacterAppearance Appearance { get; }
        public IProfile Profile { get; }
        public IActivePrayerDefinitionRepository Repository { get; }
        public IConfigurations Configurations { get; }
        public PrayerBonuses PrayerBonuses { get; }
        public Prayers Prayers { get; }
        public List<string> Messages { get; } = [];
        public int PrayerLevel { get; set; } = 99;
        public int PrayerPoints { get; set; } = 990;
        public int PrayerBonus { get; set; }
        public PrayerBook CurrentBook { get; set; } = PrayerBook.StandardBook;
        public List<IState> States { get; } = [];

        public PrayerTestRig(ActivePrayerCatalog catalog, IActivePrayerDefinitionRepository repository)
        {
            Repository = repository;
            Character = Substitute.For<ICharacter>();
            Statistics = Substitute.For<ICharacterStatistics>();
            Appearance = Substitute.For<ICharacterAppearance>();
            Appearance.PrayerIcon = PrayerIcon.None;
            Profile = Substitute.For<IProfile>();
            var events = Substitute.For<IEventManager>();
            var bonuses = Substitute.For<IBonuses>();
            Configurations = Substitute.For<IConfigurations>();
            var animationBuilder = Substitute.For<IAnimationBuilder>();
            var animationId = Substitute.For<IAnimationId>();
            var animationOptional = Substitute.For<IAnimationOptional>();
            var graphicBuilder = Substitute.For<IGraphicBuilder>();
            var graphicId = Substitute.For<IGraphicId>();
            var graphicOptional = Substitute.For<IGraphicOptional>();
            PrayerBonuses = new PrayerBonuses();

            animationBuilder.Create().Returns(animationId);
            animationId.WithId(Arg.Any<int>()).Returns(animationOptional);
            animationOptional.Build().Returns(Substitute.For<Hagalaz.Game.Abstractions.Model.IAnimation>());
            graphicBuilder.Create().Returns(graphicId);
            graphicId.WithId(Arg.Any<int>()).Returns(graphicOptional);
            graphicOptional.Build().Returns(Substitute.For<Hagalaz.Game.Abstractions.Model.IGraphic>());

            events.SendEvent(Arg.Any<IEvent>()).Returns(true);
            bonuses.GetBonus(BonusType.Prayer).Returns(_ => PrayerBonus);
            Statistics.Bonuses.Returns(bonuses);
            Statistics.PrayerBonuses.Returns(PrayerBonuses);
            Statistics.LevelForExperience(StatisticsConstants.Prayer).Returns(_ => PrayerLevel);
            Statistics.PrayerPoints.Returns(_ => PrayerPoints);
            Statistics.When(s => s.DrainPrayerPoints(Arg.Any<int>()))
                .Do(call => PrayerPoints -= call.Arg<int>());

            Profile.GetValue<PrayerBook>(ProfileConstants.PrayerSettingsBook).Returns(_ => CurrentBook);
            Character.Statistics.Returns(Statistics);
            Character.Appearance.Returns(Appearance);
            Character.Profile.Returns(Profile);
            Character.EventManager.Returns(events);
            Character.Configurations.Returns(Configurations);
            Character.When(c => c.SendChatMessage(Arg.Any<string>(), Arg.Any<ChatMessageType>(), Arg.Any<string?>()))
                .Do(call => Messages.Add(call.ArgAt<string>(0)));
            Character.When(c => c.AddState(Arg.Any<IState>()))
                .Do(call =>
                {
                    if (call.Arg<IState>() is { } state)
                    {
                        States.Add(state);
                    }
                });
            Character.When(c => c.RemoveState<RedemptionState>()).Do(_ => States.RemoveAll(s => s is RedemptionState));
            Character.When(c => c.RemoveState<RetributionState>()).Do(_ => States.RemoveAll(s => s is RetributionState));
            Character.When(c => c.RemoveState<RapidRestoreState>()).Do(_ => States.RemoveAll(s => s is RapidRestoreState));
            Character.When(c => c.RemoveState<RapidHealState>()).Do(_ => States.RemoveAll(s => s is RapidHealState));
            Character.When(c => c.RemoveState<RapidRenewalState>()).Do(_ => States.RemoveAll(s => s is RapidRenewalState));
            Character.When(c => c.RemoveState<ProtectOneItemState>()).Do(_ => States.RemoveAll(s => s is ProtectOneItemState));
            Character.When(c => c.RemoveState<TurmoilState>()).Do(_ => States.RemoveAll(s => s is TurmoilState));
            Character.When(c => c.RemoveState<BerserkerState>()).Do(_ => States.RemoveAll(s => s is BerserkerState));
            Character.When(c => c.RemoveState<SapWarriorState>()).Do(_ => States.RemoveAll(s => s is SapWarriorState));
            Character.When(c => c.RemoveState<LeechAttackState>()).Do(_ => States.RemoveAll(s => s is LeechAttackState));

            Prayers = new Prayers(Character, animationBuilder, graphicBuilder, catalog);
            Character.Prayers.Returns(Prayers);
        }
    }

    private static async Task<PrayerTestRig> CreateLoadedRigAsync()
    {
        var repository = Substitute.For<IActivePrayerDefinitionRepository>();
        repository.FindAllAsync(Arg.Any<CancellationToken>())
            .Returns(ActivePrayerDefinitionSeeder.CreateDefinitions());

        ActivePrayerCatalog catalog;
        await using (var provider = new ServiceCollection()
                         .AddScoped(_ => repository)
                         .BuildServiceProvider())
        {
            catalog = new ActivePrayerCatalog(provider);
            await catalog.LoadAsync();
        }

        // Repository was invoked exactly once during startup load and never again.
        repository.ClearReceivedCalls();
        return new PrayerTestRig(catalog, repository);
    }

    [TestMethod]
    public async Task ActivatePrayer_EnforcesLevelGatingAndZeroPrayerPointsForBothBooks()
    {
        var rig = await CreateLoadedRigAsync();

        rig.PrayerLevel = 69;
        rig.Prayers.ActivatePrayer(NormalPrayer.Piety);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.Piety));
        Assert.AreEqual("You need prayer level of 70 to use this prayer.", rig.Messages[^1]);

        rig.PrayerLevel = 70;
        rig.PrayerPoints = 0;
        rig.Prayers.ActivatePrayer(NormalPrayer.Piety);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.Piety));
        Assert.AreEqual("You need to recharge your Prayer at an altar.", rig.Messages[^1]);

        rig.PrayerPoints = 100;
        rig.Prayers.ActivatePrayer(NormalPrayer.Piety);
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.Piety));

        rig.Prayers.DeactivateAllPrayers();
        rig.CurrentBook = PrayerBook.CursesBook;
        rig.PrayerLevel = 94;
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil);
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.Turmoil));
        Assert.AreEqual("You need prayer level of 95 to use this curse.", rig.Messages[^1]);

        rig.PrayerLevel = 95;
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil);
        Assert.IsTrue(rig.Prayers.IsPraying(AncientCurses.Turmoil));

        await rig.Repository.DidNotReceiveWithAnyArgs().FindAllAsync(default);
    }

    [TestMethod]
    public async Task Tick_PreservesDrainTimingBonusScalingAndZeroDatabaseAccess()
    {
        var rig = await CreateLoadedRigAsync();

        // Standard: RapidRestore has 3600 ms base drain interval.
        // Tick drains BEFORE adding 600 ms, so drain triggers on tick 7 (accumulated 3600 ms).
        rig.PrayerPoints = 10;
        rig.Prayers.ActivatePrayer(NormalPrayer.RapidRestore);
        for (var tick = 0; tick < 6; tick++)
        {
            rig.Prayers.Tick();
        }
        Assert.AreEqual(10, rig.PrayerPoints);
        rig.Prayers.Tick();
        Assert.AreEqual(9, rig.PrayerPoints);

        // Curse: Turmoil has 200 ms base drain interval; with +30 prayer bonus, effective rate is 400 ms.
        rig.Prayers.DeactivateAllPrayers();
        rig.CurrentBook = PrayerBook.CursesBook;
        rig.PrayerPoints = 20;
        rig.PrayerBonus = 30;
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil);
        rig.Prayers.Tick(); // drain=0, acc=600
        Assert.AreEqual(20, rig.PrayerPoints);
        rig.Prayers.Tick(); // 600/400=1 drained, acc=200+600=800
        Assert.AreEqual(19, rig.PrayerPoints);
        rig.Prayers.Tick(); // 800/400=2 drained, acc=0+600=600
        Assert.AreEqual(17, rig.PrayerPoints);

        await rig.Repository.DidNotReceiveWithAnyArgs().FindAllAsync(default);
    }

    [TestMethod]
    public async Task ActivatePrayer_EnforcesMutualExclusionAndIconCombinations()
    {
        var rig = await CreateLoadedRigAsync();

        // Standard book mutual exclusion
        rig.Prayers.ActivatePrayer(NormalPrayer.ThickSkin);
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectItem);
        rig.Prayers.ActivatePrayer(NormalPrayer.RapidRestore);
        rig.Prayers.ActivatePrayer(NormalPrayer.Piety);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.ThickSkin));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.ProtectItem));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.RapidRestore));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.Piety));

        // Standard protection + summoning icon combination
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromSummoning);
        Assert.AreEqual(PrayerIcon.Summoning, rig.Appearance.PrayerIcon);
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromMelee);
        Assert.AreEqual(PrayerIcon.MeleeSummoning, rig.Appearance.PrayerIcon);
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromMagic);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.ProtectFromMelee));
        Assert.AreEqual(PrayerIcon.MageSummoning, rig.Appearance.PrayerIcon);

        // RapidHeal vs RapidRenewal
        rig.Prayers.ActivatePrayer(NormalPrayer.RapidHeal);
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.RapidHeal));
        rig.Prayers.ActivatePrayer(NormalPrayer.RapidRenewal);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.RapidHeal));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.RapidRenewal));

        // Book switch clears active prayers and bonuses
        rig.Prayers.DeactivateAllPrayers();
        Assert.IsFalse(rig.Prayers.Praying);
        Assert.AreEqual(0, rig.PrayerBonuses.GetBonus(BonusPrayerType.StaticAttack));
        Assert.AreEqual(0, rig.PrayerBonuses.GetBonus(BonusPrayerType.StaticStrength));
        Assert.AreEqual(0, rig.PrayerBonuses.GetBonus(BonusPrayerType.StaticDefence));

        // Wrong-book activation is ignored
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil);
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.Turmoil));

        // Curses book mutual exclusion & deflect icons
        rig.CurrentBook = PrayerBook.CursesBook;
        rig.Prayers.ActivatePrayer(AncientCurses.Berserker);
        rig.Prayers.ActivatePrayer(AncientCurses.SapWarrior);
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil);
        Assert.IsTrue(rig.Prayers.IsPraying(AncientCurses.Berserker));
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.SapWarrior));
        Assert.IsTrue(rig.Prayers.IsPraying(AncientCurses.Turmoil));

        rig.Prayers.ActivatePrayer(AncientCurses.DeflectSummoning);
        rig.Prayers.ActivatePrayer(AncientCurses.DeflectMelee);
        Assert.AreEqual(PrayerIcon.DeflectMeleeSummoning, rig.Appearance.PrayerIcon);
        rig.Prayers.ActivatePrayer(AncientCurses.SoulSplit);
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.DeflectSummoning));
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.DeflectMelee));
        Assert.AreEqual(PrayerIcon.SoulSplit, rig.Appearance.PrayerIcon);
    }

    [TestMethod]
    public async Task QuickPrayer_ActivatesSelectedPrayersForBothBooks()
    {
        var rig = await CreateLoadedRigAsync();

        rig.Prayers.QuickPrayer.ActivateQuickPrayer(NormalPrayer.ThickSkin);
        rig.Prayers.QuickPrayer.SwitchQuickPrayer();
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.ThickSkin));

        rig.Prayers.QuickPrayer.TurnOffQuickPrayer();
        Assert.IsFalse(rig.Prayers.Praying);

        rig.CurrentBook = PrayerBook.CursesBook;
        rig.Prayers.QuickPrayer.SelectingQuickPrayers = true;
        rig.Prayers.QuickPrayer.ActivateQuickPrayer(AncientCurses.Turmoil);
        rig.Prayers.QuickPrayer.SwitchQuickPrayer();
        Assert.IsTrue(rig.Prayers.IsPraying(AncientCurses.Turmoil));
    }

    [TestMethod]
    public async Task RefreshConfigurations_AndLegacyDeactivations_MatchPersistedMetadata()
    {
        var rig = await CreateLoadedRigAsync();

        // Standard activation bitmask (varp 1395) uses persisted ActivationBit values.
        rig.Prayers.ActivatePrayer(NormalPrayer.SharpEye);             // bit 18
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromSummoning); // bit 24 (does not conflict with SharpEye)
        rig.Configurations.Received().SendStandardConfiguration(1395, (1 << 18) | (1 << 24));
        rig.Prayers.ActivatePrayer(NormalPrayer.Rigour);               // bit 29 (deactivates SharpEye, keeps Summoning)
        rig.Configurations.Received().SendStandardConfiguration(1395, (1 << 24) | (1 << 29));

        // Legacy ThickSkin (slot 0) deactivates MysticLore (slot 12) while leaving SteelSkin (slot 13) active.
        rig.Prayers.DeactivateAllPrayers();
        rig.Prayers.ActivatePrayer(NormalPrayer.MysticLore);
        rig.Prayers.ActivatePrayer(NormalPrayer.SteelSkin);
        rig.Prayers.ActivatePrayer(NormalPrayer.ThickSkin);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.MysticLore));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.SteelSkin));

        // ProtectFromSummoning asymmetry: Smite deactivates ProtectFromSummoning, not vice versa.
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromSummoning);
        rig.Prayers.ActivatePrayer(NormalPrayer.Smite);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.ProtectFromSummoning));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.Smite));
        rig.Prayers.ActivatePrayer(NormalPrayer.ProtectFromSummoning);
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.ProtectFromSummoning));
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.Smite));

        // Curse activation bitmask (varp 1582) uses persisted ActivationBit values.
        rig.Prayers.DeactivateAllPrayers();
        rig.CurrentBook = PrayerBook.CursesBook;
        rig.Prayers.ActivatePrayer(AncientCurses.Turmoil); // bit 19
        rig.Configurations.Received().SendStandardConfiguration(1582, 1 << 19);

        // None value objects are safe no-ops.
        rig.Prayers.ActivatePrayer(NormalPrayer.None);
        rig.Prayers.ActivatePrayer(AncientCurses.None);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.None));
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.None));
    }

    [TestMethod]
    public async Task TogglePrayer_AndToggleQuickPrayer_FlipActiveStateForBothBooks()
    {
        var rig = await CreateLoadedRigAsync();

        rig.Prayers.TogglePrayer(NormalPrayer.ThickSkin);
        Assert.IsTrue(rig.Prayers.IsPraying(NormalPrayer.ThickSkin));
        rig.Prayers.TogglePrayer(NormalPrayer.ThickSkin);
        Assert.IsFalse(rig.Prayers.IsPraying(NormalPrayer.ThickSkin));

        rig.Prayers.QuickPrayer.ToggleQuickPrayer(NormalPrayer.ThickSkin);
        Assert.IsTrue(rig.Prayers.QuickPrayer.IsQuickPraying(NormalPrayer.ThickSkin));
        rig.Prayers.QuickPrayer.ToggleQuickPrayer(NormalPrayer.ThickSkin);
        Assert.IsFalse(rig.Prayers.QuickPrayer.IsQuickPraying(NormalPrayer.ThickSkin));

        rig.CurrentBook = PrayerBook.CursesBook;
        rig.Prayers.TogglePrayer(AncientCurses.Turmoil);
        Assert.IsTrue(rig.Prayers.IsPraying(AncientCurses.Turmoil));
        rig.Prayers.TogglePrayer(AncientCurses.Turmoil);
        Assert.IsFalse(rig.Prayers.IsPraying(AncientCurses.Turmoil));

        rig.Prayers.QuickPrayer.ToggleQuickPrayer(AncientCurses.Turmoil);
        Assert.IsTrue(rig.Prayers.QuickPrayer.IsQuickPraying(AncientCurses.Turmoil));
        rig.Prayers.QuickPrayer.ToggleQuickPrayer(AncientCurses.Turmoil);
        Assert.IsFalse(rig.Prayers.QuickPrayer.IsQuickPraying(AncientCurses.Turmoil));
    }
}
