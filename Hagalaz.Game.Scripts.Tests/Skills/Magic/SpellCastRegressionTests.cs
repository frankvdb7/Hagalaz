using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Features.States;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Magic;

[TestClass]
public sealed class SpellCastRegressionTests
{
    [TestMethod]
    [DataRow(false, 1963, "2,2,1", 15, 25.0)]
    [DataRow(true, 6883, "2,4,4", 60, 35.5)]
    public void BonesConversionSpell_CastChecksAndRemovesRunesBeforeConverting(bool peaches, int productId, string expectedRuneAmounts, int level, double xpPerBone)
    {
        var inventory = new ComposedTestContainer(8);
        inventory.SetItem(0, CreateMagicItem(526, 2));
        var character = Substitute.For<ICharacter>();
        character.Inventory.Returns(inventory);
        character.Statistics.Returns(Substitute.For<ICharacterStatistics>());
        var magic = Substitute.For<IMagic>();
        character.Magic.Returns(magic);
        var calls = new List<string>();
        var expectedRunes = peaches
            ? new[] { RuneType.Nature, RuneType.Water, RuneType.Earth }
            : new[] { RuneType.Earth, RuneType.Water, RuneType.Nature };
        var expectedAmounts = expectedRuneAmounts.Split(',').Select(int.Parse).ToArray();
        RuneType[] removedRunes = [];
        int[] removedAmounts = [];
        magic.CheckMagicLevel(level).Returns(_ => { calls.Add("level"); return true; });
        magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(call =>
        {
            calls.Add("runes");
            CollectionAssert.AreEqual(expectedRunes, call.ArgAt<RuneType[]>(0));
            CollectionAssert.AreEqual(expectedAmounts, call.ArgAt<int[]>(1));
            Assert.AreEqual(2, inventory.Items.GetCountById(526));
            return true;
        });
        magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(call =>
        {
            calls.Add("remove");
            removedRunes = call.ArgAt<RuneType[]>(0);
            removedAmounts = call.ArgAt<int[]>(1);
        });
        var context = Substitute.For<ICharacterContext>(); context.Character.Returns(character);
        var accessor = Substitute.For<ICharacterContextAccessor>(); accessor.Context.Returns(context);
        Func<bool> cast = peaches ? new BonesToPeaches(CreateItemBuilder(), accessor, CreateCatalog()).Cast : new BonesToBananas(CreateItemBuilder(), accessor, CreateCatalog()).Cast;

        Assert.IsTrue(cast());

        CollectionAssert.AreEqual(new[] { "level", "runes", "remove" }, calls);
        CollectionAssert.AreEqual(expectedRunes, removedRunes);
        CollectionAssert.AreEqual(expectedAmounts, removedAmounts);
        Assert.AreEqual(2, inventory.Items.GetCountById(productId));
        character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, xpPerBone * 2);
    }

    [TestMethod]
    [DataRow(false, 526, 1963)]
    [DataRow(true, 532, 6883)]
    public void BonesConversionSpell_WhenRuneRequirementFailsDoesNotConsumeBones(bool peaches, int boneId, int productId)
    {
        var inventory = new ComposedTestContainer(3); var bones = CreateMagicItem(boneId); inventory.SetItem(0, bones);
        var character = Substitute.For<ICharacter>(); character.Inventory.Returns(inventory);
        var magic = Substitute.For<IMagic>(); character.Magic.Returns(magic);
        magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(false);
        var context = Substitute.For<ICharacterContext>(); context.Character.Returns(character);
        var accessor = Substitute.For<ICharacterContextAccessor>(); accessor.Context.Returns(context);
        Func<bool> cast = peaches ? new BonesToPeaches(CreateItemBuilder(), accessor, CreateCatalog()).Cast : new BonesToBananas(CreateItemBuilder(), accessor, CreateCatalog()).Cast;

        Assert.IsFalse(cast());
        Assert.AreSame(bones, inventory.Items[0]); Assert.AreEqual(0, inventory.Items.GetCountById(productId));
        magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BonesConversionSpell_WithNoBonesStillConsumesRequirementsBeforeReturningFalse(bool peaches)
    {
        var inventory = new ComposedTestContainer(2); var unrelatedItem = CreateMagicItem(995); inventory.SetItem(0, unrelatedItem);
        var character = Substitute.For<ICharacter>(); character.Inventory.Returns(inventory);
        var magic = Substitute.For<IMagic>(); character.Magic.Returns(magic);
        magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        var context = Substitute.For<ICharacterContext>(); context.Character.Returns(character);
        var accessor = Substitute.For<ICharacterContextAccessor>(); accessor.Context.Returns(context);
        Func<bool> cast = peaches ? new BonesToPeaches(CreateItemBuilder(), accessor, CreateCatalog()).Cast : new BonesToBananas(CreateItemBuilder(), accessor, CreateCatalog()).Cast;

        Assert.IsFalse(cast());
        magic.Received(1).RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
        character.Received(1).SendChatMessage("You don't have any bones to cast this spell on.");
        Assert.AreSame(unrelatedItem, inventory.Items[0]);
    }

    [TestMethod]
    [DataRow(MagicMiscSpellId.BonesToBananas)]
    [DataRow(MagicMiscSpellId.BonesToPeaches)]
    [DataRow(MagicMiscSpellId.LowLevelAlchemy)]
    [DataRow(MagicMiscSpellId.HighLevelAlchemy)]
    public void MiscSpell_WhenMagicLevelIsTooLowRejectsWithoutConsumingRequirementsOrItems(MagicMiscSpellId spellId)
    {
        var inventory = new ComposedTestContainer(4);
        var bones = CreateMagicItem(526);
        var alchemyTarget = CreateMagicItem(100);
        alchemyTarget.ItemDefinition.HighAlchemyValue.Returns(500);
        alchemyTarget.ItemDefinition.LowAlchemyValue.Returns(300);
        inventory.SetItem(0, bones);
        inventory.SetItem(1, alchemyTarget);
        var character = CreateAlchemyCharacter(inventory, out var states);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(false);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        var accessor = CreateAccessor(character);
        var catalog = CreateCatalog();

        var result = spellId switch
        {
            MagicMiscSpellId.BonesToBananas => new BonesToBananas(CreateItemBuilder(), accessor, catalog).Cast(),
            MagicMiscSpellId.BonesToPeaches => new BonesToPeaches(CreateItemBuilder(), accessor, catalog).Cast(),
            MagicMiscSpellId.LowLevelAlchemy => new LowLevelAlchemy(CreateItemBuilder(), accessor, catalog).Cast(alchemyTarget),
            MagicMiscSpellId.HighLevelAlchemy => new HighLevelAlchemy(CreateItemBuilder(), accessor, catalog).Cast(alchemyTarget),
            _ => throw new ArgumentOutOfRangeException(nameof(spellId), spellId, null)
        };

        Assert.IsFalse(result);
        Assert.AreSame(bones, inventory.Items[0]);
        Assert.AreSame(alchemyTarget, inventory.Items[1]);
        character.Magic.DidNotReceive().CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
        character.Magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
        character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, Arg.Any<double>());
        character.DidNotReceive().QueueAnimation(Arg.Any<IAnimation>());
        Assert.IsEmpty(states);
    }

    [TestMethod]
    public void Alchemy_HouseSupplyLeavesItemAndRunesUntouched()
    {
        var inventory = new ComposedTestContainer(3);
        var supply = Substitute.For<IItem>();
        supply.Id.Returns(7740);
        supply.Count.Returns(1);
        supply.ItemDefinition.HighAlchemyValue.Returns(500);
        supply.ItemScript.Returns(Substitute.For<IItemScript, IHouseSupplyItemScript>());
        inventory.SetItem(0, supply);
        var character = CreateAlchemyCharacter(inventory, out _);
        var spell = new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog());

        Assert.IsFalse(spell.Cast(supply));
        Assert.AreSame(supply, inventory.Items[0]);
        character.Magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
    }

    [TestMethod]
    [DataRow(false, 12345, 712, 112, 31)]
    [DataRow(true, 54321, 713, 113, 65)]
    public void Alchemy_CastUsesSpellSpecificValueEffectsAndState(bool high, int value, int animation, int graphic, int xp)
    {
        var inventory = new ComposedTestContainer(4); var source = CreateMagicItem(100);
        var definition = Substitute.For<IItemDefinition>();
        if (high) definition.HighAlchemyValue.Returns(value); else definition.LowAlchemyValue.Returns(value);
        ((MagicItem)source).SetDefinition(definition); inventory.SetItem(0, source);
        var character = CreateAlchemyCharacter(inventory, out var states);
        var expectedRunes = new[] { RuneType.Fire, RuneType.Nature };
        var expectedCounts = high ? new[] { 5, 1 } : new[] { 3, 1 };
        RuneType[] removedRunes = [];
        int[] removedCounts = [];
        var context = Substitute.For<ICharacterContext>(); context.Character.Returns(character);
        var accessor = Substitute.For<ICharacterContextAccessor>(); accessor.Context.Returns(context);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(call =>
        {
            Assert.AreEqual(high ? 55 : 21, call.Arg<int>());
            return true;
        });
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(call =>
        {
            CollectionAssert.AreEqual(expectedRunes, call.ArgAt<RuneType[]>(0));
            CollectionAssert.AreEqual(expectedCounts, call.ArgAt<int[]>(1));
            return true;
        });
        character.Magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(call =>
        {
            removedRunes = call.ArgAt<RuneType[]>(0);
            removedCounts = call.ArgAt<int[]>(1);
        });
        var spell = high ? (object)new HighLevelAlchemy(CreateItemBuilder(), accessor, CreateCatalog()) : new LowLevelAlchemy(CreateItemBuilder(), accessor, CreateCatalog());

        Assert.IsTrue(high ? ((HighLevelAlchemy)spell).Cast(source) : ((LowLevelAlchemy)spell).Cast(source));

        CollectionAssert.AreEqual(expectedRunes, removedRunes);
        CollectionAssert.AreEqual(expectedCounts, removedCounts);
        Assert.AreEqual(0, inventory.Items.GetCountById(100)); Assert.AreEqual(value, inventory.Items.GetCountById(995)); Assert.AreEqual(0, character.MoneyPouch.Count);
        character.Received(1).QueueAnimation(Arg.Is<IAnimation>(x => x.Id == animation));
        character.Received(1).QueueGraphic(Arg.Is<IGraphic>(x => x.Id == graphic));
        character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, xp);
        character.Configurations.Received(1).SendGlobalCs2Int(168, 7);
        Assert.IsInstanceOfType<AlchingState>(states.Single()); Assert.AreEqual(2, ((AlchingState)states.Single()).TicksLeft);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Alchemy_WhenRuneRequirementFailsRejectsWithoutChangingInventoryOrAwardingEffects(bool high)
    {
        var inventory = new ComposedTestContainer(3);
        var source = CreateMagicItem(100);
        source.ItemDefinition.HighAlchemyValue.Returns(500);
        source.ItemDefinition.LowAlchemyValue.Returns(300);
        var coins = CreateMagicItem(995, 25);
        var unrelatedItem = CreateMagicItem(200);
        inventory.SetItem(0, source);
        inventory.SetItem(1, coins);
        inventory.SetItem(2, unrelatedItem);
        var character = CreateAlchemyCharacter(inventory, out var states);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(call =>
        {
            Assert.AreEqual(high ? 55 : 21, call.Arg<int>());
            return true;
        });
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(false);

        var spell = high
            ? (object)new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog())
            : new LowLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog());
        var result = high ? ((HighLevelAlchemy)spell).Cast(source) : ((LowLevelAlchemy)spell).Cast(source);

        Assert.IsFalse(result);
        Assert.AreSame(source, inventory.Items[0]);
        Assert.AreSame(coins, inventory.Items[1]);
        Assert.AreSame(unrelatedItem, inventory.Items[2]);
        Assert.AreEqual(0, character.MoneyPouch.Count);
        character.Magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());
        character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, Arg.Any<double>());
        character.DidNotReceive().QueueAnimation(Arg.Any<IAnimation>());
        character.DidNotReceive().QueueGraphic(Arg.Any<IGraphic>());
        character.Configurations.DidNotReceive().SendGlobalCs2Int(168, 7);
        Assert.IsEmpty(states);
    }

    [TestMethod]
    public void Alchemy_RejectsExistingStateMissingItemAndNoDestinationCapacity()
    {
        var inventory = new ComposedTestContainer(2); var source = CreateMagicItem(1963, 2);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source);
        var character = CreateAlchemyCharacter(inventory, out var states); var accessor = CreateAccessor(character);
        var spell = new HighLevelAlchemy(CreateItemBuilder(), accessor, CreateCatalog());
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        character.HasState<AlchingState>().Returns(true);
        Assert.IsFalse(spell.Cast(source)); Assert.AreSame(source, inventory.Items[0]);
        Assert.AreEqual(0, inventory.Items.GetCountById(995));

        character.HasState<AlchingState>().Returns(false); inventory.Items.Remove(source, 0);
        Assert.IsFalse(spell.Cast(source));

        inventory.SetItem(0, source); inventory.SetItem(1, CreateMagicItem(200));
        Assert.IsTrue(character.MoneyPouch.Add(int.MaxValue));
        Assert.IsFalse(spell.Cast(source)); Assert.AreSame(source, inventory.Items[0]);
        character.Received(1).SendChatMessage("Not enough space in your inventory.");
        Assert.AreEqual(int.MaxValue, character.MoneyPouch.Count);
        character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, Arg.Any<double>());
        Assert.AreEqual(0, states.Count);
    }

    [TestMethod]
    public void Alchemy_FullInventoryWithStackedTargetPaysExactCoinsToPouch()
    {
        var inventory = new ComposedTestContainer(2); var source = CreateMagicItem(1963, 3);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source); inventory.SetItem(1, CreateMagicItem(200));
        var character = CreateAlchemyCharacter(inventory, out var states);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);

        Assert.IsTrue(new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog()).Cast(source));

        Assert.AreEqual(2, inventory.Items.GetCountById(1963)); Assert.AreEqual(500, character.MoneyPouch.Count);
        Assert.AreEqual(0, inventory.Items.GetCountById(995)); Assert.AreEqual(1, states.Count);
        character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, 65);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Alchemy_WhenPouchIsFullPaysExactCoinsToInventory(bool existingCoinStack)
    {
        var inventory = new ComposedTestContainer(3); var source = CreateMagicItem(1963, 3); var runes = CreateMagicItem(554, 5);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source); inventory.SetItem(1, runes);
        if (existingCoinStack) inventory.SetItem(2, CreateMagicItem(995, 100)); else inventory.SetItem(2, null);
        var character = CreateAlchemyCharacter(inventory, out var states);
        Assert.IsTrue(character.MoneyPouch.Add(int.MaxValue));
        if (!existingCoinStack) Assert.AreEqual(0, inventory.Items.GetCountById(995));
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        character.Magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(_ => inventory.SetItem(1, CreateMagicItem(554, 4)));

        Assert.IsTrue(new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog()).Cast(source));

        Assert.AreEqual(2, inventory.Items.GetCountById(1963)); Assert.AreEqual(4, inventory.Items.GetCountById(554));
        Assert.AreEqual(int.MaxValue, character.MoneyPouch.Count); Assert.AreEqual(existingCoinStack ? 600 : 500, inventory.Items.GetCountById(995));
        Assert.AreEqual(1, states.Count); character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, 65);
    }

    [TestMethod]
    public void Alchemy_FailedCoinCreditRollsBackRunesAndItem()
    {
        var inventory = new ComposedTestContainer(2); var source = CreateMagicItem(1963, 3); var runes = CreateMagicItem(554, 5);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source); inventory.SetItem(1, runes);
        var character = CreateAlchemyCharacter(inventory, out var states);
        Assert.IsTrue(character.MoneyPouch.Add(int.MaxValue));
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        character.Magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(_ => inventory.SetItem(1, CreateMagicItem(554, 4)));

        Assert.IsFalse(new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog()).Cast(source));

        Assert.AreEqual(3, inventory.Items.GetCountById(1963)); Assert.AreEqual(5, inventory.Items.GetCountById(554));
        Assert.AreEqual(int.MaxValue, character.MoneyPouch.Count); Assert.AreEqual(0, states.Count);
        character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, Arg.Any<double>());
    }

    [TestMethod]
    public void Alchemy_WhenRuneCostLeavesTargetRuneStackSurvivingTheCastCompletes()
    {
        var inventory = new ComposedTestContainer(2); var source = CreateMagicItem(561, 2);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source);
        var character = CreateAlchemyCharacter(inventory, out var states);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        character.Magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(_ => inventory.SetItem(0, CreateMagicItem(561)));

        Assert.IsTrue(new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog()).Cast(source));

        Assert.AreEqual(0, inventory.Items.GetCountById(561)); Assert.AreEqual(500, inventory.Items.GetCountById(995)); Assert.AreEqual(1, states.Count);
    }

    [TestMethod]
    public void Alchemy_WhenRuneRemovalConsumesTheTargetItemNothingIsCommitted()
    {
        var inventory = new ComposedTestContainer(2); var source = CreateMagicItem(554, 5);
        source.ItemDefinition.HighAlchemyValue.Returns(500); inventory.SetItem(0, source);
        var character = CreateAlchemyCharacter(inventory, out var states);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true); character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        character.Magic.When(x => x.RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>())).Do(_ => inventory.Items.Remove(source, 0));

        Assert.IsFalse(new HighLevelAlchemy(CreateItemBuilder(), CreateAccessor(character), CreateCatalog()).Cast(source));

        Assert.AreSame(source, inventory.Items[0]); Assert.AreEqual(0, character.MoneyPouch.Count); Assert.AreEqual(0, states.Count);
    }

    private static ICharacter CreateAlchemyCharacter(ComposedTestContainer inventory, out List<IState> states)
    {
        states = [];
        var character = Substitute.For<ICharacter>(); character.Inventory.Returns(inventory);
        character.Statistics.Returns(Substitute.For<ICharacterStatistics>()); character.Magic.Returns(Substitute.For<IMagic>());
        character.Configurations.Returns(Substitute.For<IConfigurations>()); var pouch = new MoneyPouchContainer(character, CreateItemBuilder()); character.MoneyPouch.Returns(pouch);
        character.HasState<AlchingState>().Returns(false); character.AddState(Arg.Do<IState>(states.Add));
        return character;
    }

    private static ICharacterContextAccessor CreateAccessor(ICharacter character)
    { var context = Substitute.For<ICharacterContext>(); context.Character.Returns(character); var accessor = Substitute.For<ICharacterContextAccessor>(); accessor.Context.Returns(context); return accessor; }

    private static IItemBuilder CreateItemBuilder() => new TestItemBuilder(CreateMagicItem);

    private static IMagicMiscSpellCatalog CreateCatalog() => new TestMiscSpellCatalog();

    private sealed class TestMiscSpellCatalog : IMagicMiscSpellCatalog
    {
        public MagicMiscSpellDto GetDefinition(MagicMiscSpellId id) => id switch
        {
            MagicMiscSpellId.BonesToBananas => new MagicMiscSpellDto { Id = id, RequiredLevel = 15, BaseExperience = 25, RequiredRunes = ImmutableArray.Create(RuneType.Earth, RuneType.Water, RuneType.Nature), RequiredRuneCounts = ImmutableArray.Create(2, 2, 1) },
            MagicMiscSpellId.BonesToPeaches => new MagicMiscSpellDto { Id = id, RequiredLevel = 60, BaseExperience = 35.5, RequiredRunes = ImmutableArray.Create(RuneType.Nature, RuneType.Water, RuneType.Earth), RequiredRuneCounts = ImmutableArray.Create(2, 4, 4) },
            MagicMiscSpellId.LowLevelAlchemy => new MagicMiscSpellDto { Id = id, RequiredLevel = 21, BaseExperience = 31, RequiredRunes = ImmutableArray.Create(RuneType.Fire, RuneType.Nature), RequiredRuneCounts = ImmutableArray.Create(3, 1) },
            MagicMiscSpellId.HighLevelAlchemy => new MagicMiscSpellDto { Id = id, RequiredLevel = 55, BaseExperience = 65, RequiredRunes = ImmutableArray.Create(RuneType.Fire, RuneType.Nature), RequiredRuneCounts = ImmutableArray.Create(5, 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
        };
    }

    private static IItem CreateMagicItem(int id, int count = 1) => new MagicItem(id, count);

    private sealed class MagicItem(int id, int count) : IItem
    {
        private IItemDefinition _definition = MakeDefinition(id);
        private readonly IItemScript _script = MakeScript();
        public int Id { get; } = id;
        public long[] ExtraData => [];
        public int Count { get; set; } = count;
        public string Name => $"Test item {Id}";
        public IItemDefinition ItemDefinition => _definition;
        public IEquipmentDefinition EquipmentDefinition { get; } = Substitute.For<IEquipmentDefinition>();
        public IItemScript ItemScript => _script;
        public IEquipmentScript EquipmentScript { get; } = Substitute.For<IEquipmentScript>();
        public IItem Clone() => new MagicItem(Id, Count) { _definition = _definition };
        public IItem Clone(int newCount) => new MagicItem(Id, newCount) { _definition = _definition };
        public bool Equals(IItem otherItem, bool ignoreCount = true) => otherItem is not null && Id == otherItem.Id && (ignoreCount || Count == otherItem.Count);
        public string? SerializeExtraData() => null;
        public void SetDefinition(IItemDefinition definition) => _definition = definition;
        private static IItemDefinition MakeDefinition(int itemId)
        { var d = Substitute.For<IItemDefinition>(); d.Stackable.Returns(itemId is 995 or 1963 or 6883); return d; }
        private static IItemScript MakeScript()
        { var s = Substitute.For<IItemScript>(); s.CanStackItem(Arg.Any<IItem>(), Arg.Any<IItem>(), Arg.Any<bool>()).Returns(true); return s; }
    }
}
