using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Combat.Magic;
using Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;
using Hagalaz.Game.Scripts.Skills.Magic.TeleportSpells;
using Hagalaz.Game.Scripts.Widgets.Tabs;
using Hagalaz.Game.Common;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Widgets.Tabs;

[TestClass]
public sealed class SpellBookTabTests
{
    [TestMethod]
    [DataRow(MagicBook.StandardBook, ComponentClickType.Option6Click)]
    [DataRow(MagicBook.AncientBook, ComponentClickType.LeftClick)]
    public void OnOpen_AutocastHandlerRejectsTheOtherBooksClickType(MagicBook book, ComponentClickType clickType)
    {
        using var fixture = OpenSpellBook(book);
        const int sharedButton = 25;

        Assert.IsFalse(fixture.ClickHandlers[sharedButton](sharedButton, clickType, 41, 42));

        Assert.IsFalse(fixture.Character.Magic.ReceivedCalls()
            .Any(call => call.GetMethodInfo().Name == nameof(IMagic.SetAutoCastingSpell)));
    }

    [TestMethod]
    public void ResolveThroughDependencyInjection_WithExplicitProjectileBuilder_DoesNotRequireGlobalInitialization()
    {
        using var provider = CreateProvider();

        var script = provider.GetRequiredService<SpellBookTab>();

        Assert.IsNotNull(script);
    }

    [TestMethod]
    public void CreateTeleports_UsesBookAndButtonAndRetainsCastRequirements()
    {
        var definitions = new[]
        {
            new TeleportSpellDto
            {
                ButtonId = 40,
                SpellBook = MagicBook.StandardBook,
                CoordX = 3213,
                CoordY = 3428,
                Distance = 5,
                RequiredLevel = 25,
                Experience = 35,
                RequiredRunes = [RuneType.Law, RuneType.Fire, RuneType.Air],
                RequiredRuneCounts = [1, 1, 3]
            },
            new TeleportSpellDto
            {
                ButtonId = 40,
                SpellBook = MagicBook.AncientBook,
                CoordX = 3097,
                CoordY = 9869,
                Distance = 1,
                RequiredLevel = 54,
                Experience = 64,
                RequiredRunes = [RuneType.Law, RuneType.Fire, RuneType.Air],
                RequiredRuneCounts = [2, 1, 1]
            },
            new TeleportSpellDto
            {
                ButtonId = 40,
                SpellBook = MagicBook.LunarBook,
                CoordX = 2613,
                CoordY = 3381,
                Distance = 2,
                RequiredLevel = 85,
                Experience = 89,
                RequiredRunes = [RuneType.Astral, RuneType.Law, RuneType.Water],
                RequiredRuneCounts = [3, 3, 8]
            }
        };

        var teleports = SpellBookTab.CreateTeleports(definitions);
        var standard = (StandardTeleportScript)teleports.Normal[40];
        var ancient = teleports.Ancient[40];
        var character = Substitute.For<ICharacter>();
        character.Magic.CheckMagicLevel(25).Returns(true);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);

        Assert.AreEqual(3213, standard.Destination.X);
        Assert.AreEqual(3428, standard.Destination.Y);
        Assert.AreEqual(5, standard.TeleportDistance);
        Assert.AreEqual(35, standard.MagicExperience);
        Assert.IsTrue(standard.CanTeleport(character));
        character.Magic.Received(1).CheckRunes(
            Arg.Is<RuneType[]>(runes => runes.SequenceEqual(new[] { RuneType.Law, RuneType.Fire, RuneType.Air })),
            Arg.Is<int[]>(counts => counts.SequenceEqual(new[] { 1, 1, 3 })));
        standard.OnTeleportStarted(character);
        character.Magic.Received(1).RemoveRunes(
            Arg.Is<RuneType[]>(runes => runes.SequenceEqual(new[] { RuneType.Law, RuneType.Fire, RuneType.Air })),
            Arg.Is<int[]>(counts => counts.SequenceEqual(new[] { 1, 1, 3 })));

        Assert.AreEqual(MagicBook.AncientBook, ancient.Book);
        Assert.AreEqual(3097, ancient.Destination.X);
        Assert.AreEqual(2613, teleports.Lunar[40].Destination.X);
        Assert.AreEqual(1, teleports.Normal.Count);
        Assert.AreEqual(1, teleports.Ancient.Count);
        Assert.AreEqual(1, teleports.Lunar.Count);
    }

    [TestMethod]
    [DataRow(33)]
    [DataRow(65)]
    public void OnOpen_PreservesFailedBoneSpellHandlerWhenTeleportSharesButton(int buttonId)
    {
        var definition = new TeleportSpellDto
        {
            ButtonId = buttonId,
            SpellBook = MagicBook.StandardBook,
            RequiredRunes = [],
            RequiredRuneCounts = []
        };
        using var fixture = OpenSpellBook(MagicBook.StandardBook, [definition]);

        if (buttonId == 33)
        {
            fixture.BonesToBananas.Cast().Returns(false);
        }
        else
        {
            fixture.BonesToPeaches.Cast().Returns(false);
        }

        Assert.IsFalse(fixture.ClickHandlers[buttonId](buttonId, ComponentClickType.LeftClick, 0, 0));
        if (buttonId == 33)
        {
            fixture.BonesToBananas.Received(1).Cast();
        }
        else
        {
            fixture.BonesToPeaches.Received(1).Cast();
        }

        fixture.Character.Magic.DidNotReceive().CheckMagicLevel(Arg.Any<int>());
        Assert.AreEqual(0, fixture.QueuedTasks.Count);
    }

    [TestMethod]
    public void OnOpen_PreservesVengeanceHandlerWhenTeleportSharesButton()
    {
        const int buttonId = 37;
        var teleport = new TeleportSpellDto
        {
            ButtonId = buttonId,
            SpellBook = MagicBook.LunarBook,
            RequiredLevel = 1,
            Experience = 71,
            RequiredRunes = ImmutableArray.Create(RuneType.Law),
            RequiredRuneCounts = ImmutableArray.Create(1)
        };
        using var fixture = OpenSpellBook(MagicBook.LunarBook, [teleport]);
        fixture.Character.Statistics.LevelForExperience(StatisticsConstants.Magic).Returns(99);
        fixture.Character.Statistics.GetSkillLevel(StatisticsConstants.Magic).Returns(99);

        Assert.IsTrue(fixture.ClickHandlers[buttonId](buttonId, ComponentClickType.LeftClick, 0, 0));

        fixture.Character.Magic.Received(1).RemoveRunes(
            Arg.Is<RuneType[]>(runes => runes.SequenceEqual(new[] { RuneType.Astral, RuneType.Death, RuneType.Earth })),
            Arg.Is<int[]>(counts => counts.SequenceEqual(new[] { 4, 2, 10 })));
        fixture.Character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, 112.0);
        fixture.Character.Magic.DidNotReceive().RemoveRunes(
            Arg.Is<RuneType[]>(runes => runes.SequenceEqual(new[] { RuneType.Law })),
            Arg.Is<int[]>(counts => counts.SequenceEqual(new[] { 1 })));
    }

    [TestMethod]
    public void OnOpen_PreservesConfiguredCombatHandlerWhenTeleportSharesButton()
    {
        const int buttonId = 40;
        var teleport = new TeleportSpellDto
        {
            ButtonId = buttonId,
            SpellBook = MagicBook.StandardBook,
            RequiredRunes = [],
            RequiredRuneCounts = []
        };
        var combatSpell = CreateDefinition(buttonId, MagicBook.StandardBook, 10);
        using var fixture = OpenSpellBook(MagicBook.StandardBook, [teleport], [combatSpell]);

        Assert.IsTrue(fixture.ClickHandlers[buttonId](buttonId, ComponentClickType.LeftClick, 0, 0));

        fixture.Character.Magic.Received(1).SetAutoCastingSpell(Arg.Is<ICombatSpell>(spell => spell is StandardCombatSpell));
        Assert.AreEqual(0, fixture.QueuedTasks.Count);
    }

    [TestMethod]
    [DataRow(MagicBook.StandardBook)]
    [DataRow(MagicBook.AncientBook)]
    [DataRow(MagicBook.LunarBook)]
    public void OnOpen_TeleportClickExecutesConfiguredCastAndCompletion(MagicBook book)
    {
        var (x, y, level, experience, runes, counts) = book switch
        {
            MagicBook.StandardBook => (3213, 3428, 25, 35d, new[] { RuneType.Law, RuneType.Fire, RuneType.Air }, new[] { 1, 1, 3 }),
            MagicBook.AncientBook => (3097, 9869, 54, 64d, new[] { RuneType.Law, RuneType.Fire, RuneType.Air }, new[] { 2, 1, 1 }),
            MagicBook.LunarBook => (2613, 3381, 85, 89d, new[] { RuneType.Astral, RuneType.Law, RuneType.Water }, new[] { 3, 3, 8 }),
            _ => throw new ArgumentOutOfRangeException(nameof(book), book, null)
        };
        var definition = new TeleportSpellDto
        {
            ButtonId = 40,
            SpellBook = book,
            CoordX = (ushort)x,
            CoordY = (ushort)y,
            CoordZ = 0,
            Distance = 0,
            RequiredLevel = (byte)level,
            Experience = experience,
            RequiredRunes = runes.ToImmutableArray(),
            RequiredRuneCounts = counts.ToImmutableArray()
        };
        using var fixture = OpenSpellBook(book, [definition]);
        var areaScript = Substitute.For<IAreaScript>();
        areaScript.CanDoStandardTeleport(fixture.Character).Returns(true);
        var area = Substitute.For<IArea>();
        area.Script.Returns(areaScript);
        fixture.Character.Area.Returns(area);
        fixture.Character.EventManager.SendEvent(Arg.Any<IEvent>()).Returns(true);
        var mapRegionService = Substitute.For<IMapRegionService>();
        using var characterServices = new ServiceCollection().AddSingleton(mapRegionService).BuildServiceProvider();
        fixture.Character.ServiceProvider.Returns(characterServices);

        fixture.Character.Magic.CheckMagicLevel(level).Returns(false);
        Assert.IsTrue(fixture.ClickHandlers[40](40, ComponentClickType.LeftClick, 0, 0));
        Assert.AreEqual(0, fixture.QueuedTasks.Count);
        fixture.Character.Magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());

        fixture.Character.Magic.CheckMagicLevel(level).Returns(true);
        fixture.Character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(false);
        Assert.IsTrue(fixture.ClickHandlers[40](40, ComponentClickType.LeftClick, 0, 0));
        Assert.AreEqual(0, fixture.QueuedTasks.Count);
        fixture.Character.Magic.DidNotReceive().RemoveRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>());

        fixture.Character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        Assert.IsTrue(fixture.ClickHandlers[40](40, ComponentClickType.LeftClick, 0, 0));
        Assert.AreEqual(2, fixture.QueuedTasks.Count);
        fixture.Character.Magic.Received(1).RemoveRunes(
            Arg.Is<RuneType[]>(actualRunes => actualRunes.SequenceEqual(runes)),
            Arg.Is<int[]>(actualCounts => actualCounts.SequenceEqual(counts)));

        for (var tick = 0; tick < 3; tick++)
        {
            foreach (var task in fixture.QueuedTasks)
            {
                task.Tick();
            }
        }

        fixture.Character.Movement.DidNotReceive().Teleport(Arg.Any<ITeleport>());
        fixture.Character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, experience);

        foreach (var task in fixture.QueuedTasks)
        {
            task.Tick();
        }

        fixture.Character.Movement.Received(1).Teleport(Arg.Is<ITeleport>(teleport =>
            teleport.Location.X == x && teleport.Location.Y == y && teleport.Location.Z == 0));
        fixture.Character.Statistics.DidNotReceive().AddExperience(StatisticsConstants.Magic, experience);

        foreach (var task in fixture.QueuedTasks)
        {
            task.Tick();
        }

        fixture.Character.Statistics.Received(1).AddExperience(StatisticsConstants.Magic, experience);
    }

    [TestMethod]
    public void StandardTeleportScript_RejectsMissingLevelOrRunes()
    {
        var spell = new StandardTeleportScript(
            MagicBook.StandardBook,
            3213,
            3428,
            0,
            5,
            25,
            35,
            [RuneType.Law, RuneType.Fire, RuneType.Air],
            [1, 1, 3]);
        var character = Substitute.For<ICharacter>();
        character.Magic.CheckMagicLevel(25).Returns(false);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);

        Assert.IsFalse(spell.CanTeleport(character));

        character.Magic.CheckMagicLevel(25).Returns(true);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(false);

        Assert.IsFalse(spell.CanTeleport(character));
    }

    [TestMethod]
    public void HomeTeleport_KeepsItsDedicatedQueuedTaskBehavior()
    {
        var destination = Location.Create(3200, 3200, 0);
        var character = Substitute.For<ICharacter>();
        var homeTeleport = new AllowedHomeTeleport(destination);

        homeTeleport.PerformTeleport(character);

        character.Received(1).Interrupt(homeTeleport);
        character.Movement.Received(1).Lock(true);
        character.Received(1).QueueTask(Arg.Is<ITaskItem>(task => task is HomeTeleportTask));
    }

    private sealed class AllowedHomeTeleport(ILocation destination) : HomeTeleport(destination)
    {
        public override bool CanPerformTeleport(ICharacter caster) => true;
    }

    [TestMethod]
    [DynamicData(nameof(AncientButtons))]
    public void CreateAncientSpells_MapsEachSpellbookButtonToItsFamilyAndSpellType(int buttonId, Type family, int spellType)
    {
        using var provider = CreateProvider();
        var spells = provider.GetRequiredService<SpellBookTab>().CreateAncientSpells(CreateDefinitions());

        var spell = (AncientCombatSpell)spells[buttonId];
        Assert.IsInstanceOfType(spell, family);
        Assert.AreEqual(spellType, spell.SpellType);
        Assert.AreEqual(buttonId, spell.Dto.ButtonId);
    }

    [TestMethod]
    public void CreateAncientSpells_IgnoresStandardBookDefinitionsSharingAButtonId()
    {
        using var provider = CreateProvider();
        var definitions = CreateDefinitions().Append(new CombatSpellDto { ButtonId = 25, SpellBook = MagicBook.StandardBook, RequiredLevel = 1 }).ToArray();

        var spells = provider.GetRequiredService<SpellBookTab>().CreateAncientSpells(definitions);

        Assert.HasCount(20, spells);
        Assert.AreEqual(MagicBook.AncientBook, ((AncientCombatSpell)spells[25]).Dto.SpellBook);
    }

    [TestMethod]
    public void CreateAncientSpells_LeavesAButtonWithoutAPersistedDefinitionUncastable()
    {
        using var provider = CreateProvider();
        var definitions = CreateDefinitions().Where(definition => definition.ButtonId != 31).ToArray();

        var spells = provider.GetRequiredService<SpellBookTab>().CreateAncientSpells(definitions);

        Assert.HasCount(19, spells);
        Assert.IsFalse(spells.ContainsKey(31));
    }

    /// <summary>
    ///     Each Ancient spellbook button with the family and spell type it casts: a family occupies four consecutive buttons laid out as rush, blitz, burst, barrage.
    /// </summary>
    public static IEnumerable<object[]> AncientButtons
    {
        get
        {
            var families = new[] { typeof(AncientIceCombatSpell), typeof(AncientBloodCombatSpell), typeof(AncientSmokeCombatSpell), typeof(AncientShadowCombatSpell), typeof(AncientMiasmicCombatSpell) };
            int[] typeByOffset = [0, 2, 1, 3];
            for (var family = 0; family < families.Length; family++)
            {
                for (var offset = 0; offset < typeByOffset.Length; offset++)
                {
                    yield return [20 + family * 4 + offset, families[family], typeByOffset[offset]];
                }
            }
        }
    }

    [TestMethod]
    [DynamicData(nameof(AncientButtons))]
    public void OnOpen_AncientBook_AutocastAndCastHandlersSelectTheirOwnRow(int buttonId, Type family, int spellType)
    {
        using var fixture = OpenSpellBook(MagicBook.AncientBook);

        Assert.IsTrue(fixture.ClickHandlers[buttonId](buttonId, ComponentClickType.Option6Click, 0, 0));
        var autocast = (AncientCombatSpell)fixture.Character.Magic.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IMagic.SetAutoCastingSpell)).GetArguments()[0]!;
        AssertAncientRow(autocast, buttonId, family, spellType);

        Assert.IsTrue(fixture.UseOnCreatureHandlers[buttonId](buttonId, Substitute.For<ICreature>(), false, 0, 0));
        AssertAncientRow((AncientCombatSpell)fixture.Character.Magic.SelectedSpell!, buttonId, family, spellType);
    }

    [TestMethod]
    [DataRow(25)]
    [DataRow(28)]
    [DataRow(39)]
    public void OnOpen_StandardBook_HandlersSelectTheStandardRowNotTheCollidingAncientOne(int buttonId)
    {
        using var fixture = OpenSpellBook(MagicBook.StandardBook);

        Assert.IsTrue(fixture.ClickHandlers[buttonId](buttonId, ComponentClickType.LeftClick, 0, 0));
        var autocast = (StandardCombatSpell)fixture.Character.Magic.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IMagic.SetAutoCastingSpell)).GetArguments()[0]!;
        Assert.AreEqual(StandardRowLevel(buttonId), autocast.Dto.RequiredLevel);
        Assert.AreEqual(MagicBook.StandardBook, autocast.Dto.SpellBook);

        Assert.IsTrue(fixture.UseOnCreatureHandlers[buttonId](buttonId, Substitute.For<ICreature>(), false, 0, 0));
        Assert.AreEqual(StandardRowLevel(buttonId), ((StandardCombatSpell)fixture.Character.Magic.SelectedSpell!).Dto.RequiredLevel);
    }

    private static int AncientRowLevel(int buttonId) => 1000 + buttonId;

    private static int StandardRowLevel(int buttonId) => 2000 + buttonId;

    private static void AssertAncientRow(AncientCombatSpell spell, int buttonId, Type family, int spellType)
    {
        Assert.IsInstanceOfType(spell, family);
        Assert.AreEqual(spellType, spell.SpellType);
        Assert.AreEqual(AncientRowLevel(buttonId), spell.Dto.RequiredLevel);
        Assert.AreEqual(MagicBook.AncientBook, spell.Dto.SpellBook);
    }

    private sealed record OpenedSpellBook(
        ICharacter Character,
        Dictionary<int, OnComponentClick> ClickHandlers,
        Dictionary<int, OnComponentUsedOnCreature> UseOnCreatureHandlers,
        List<ITaskItem> QueuedTasks,
        IBonesToBananas BonesToBananas,
        IBonesToPeaches BonesToPeaches,
        ServiceProvider Provider) : IDisposable
    {
        public void Dispose() => Provider.Dispose();
    }

    /// <summary>
    ///     Opens the real tab for a character on the given book with Ancient rows 20-39 and standard rows that collide on some of those buttons.
    ///     Each row carries a distinct level so the test can tell which row a handler selected.
    /// </summary>
    private static OpenedSpellBook OpenSpellBook(
        MagicBook book,
        IReadOnlyList<TeleportSpellDto>? teleportDefinitions = null,
        IReadOnlyList<CombatSpellDto>? additionalCombatDefinitions = null)
    {
        var character = Substitute.For<ICharacter>();
        var bonesToBananas = Substitute.For<IBonesToBananas>();
        var bonesToPeaches = Substitute.For<IBonesToPeaches>();
        var queuedTasks = new List<ITaskItem>();
        character.When(caster => caster.QueueTask(Arg.Any<ITaskItem>())).Do(call => queuedTasks.Add(call.Arg<ITaskItem>()));
        character.Profile.GetValue(Arg.Any<string>(), Arg.Any<MagicBook>()).Returns(book);
        character.Magic.CheckMagicLevel(Arg.Any<int>()).Returns(true);
        character.Magic.CheckRunes(Arg.Any<RuneType[]>(), Arg.Any<int[]>()).Returns(true);
        var accessor = Substitute.For<ICharacterContextAccessor>();
        accessor.Context.Character.Returns(character);

        var definitions = Enumerable.Range(20, 20)
            .Select(buttonId => CreateDefinition(buttonId, MagicBook.AncientBook, AncientRowLevel(buttonId)))
            .Concat(new[] { 25, 28, 30, 32, 34, 36, 39 }.Select(buttonId => CreateDefinition(buttonId, MagicBook.StandardBook, StandardRowLevel(buttonId))))
            .Concat(additionalCombatDefinitions ?? Array.Empty<CombatSpellDto>())
            .ToArray();
        var catalog = Substitute.For<ICombatSpellCatalog>();
        catalog.CombatSpells.Returns(definitions);

        var clickHandlers = new Dictionary<int, OnComponentClick>();
        var useOnCreatureHandlers = new Dictionary<int, OnComponentUsedOnCreature>();
        var widget = Substitute.For<IWidget>();
        widget.When(w => w.AttachClickHandler(Arg.Any<int>(), Arg.Any<OnComponentClick>())).Do(call => clickHandlers[call.ArgAt<int>(0)] = call.ArgAt<OnComponentClick>(1));
        widget.When(w => w.AttachUseOnCreatureHandler(Arg.Any<int>(), Arg.Any<OnComponentUsedOnCreature>()))
            .Do(call => useOnCreatureHandlers[call.ArgAt<int>(0)] = call.ArgAt<OnComponentUsedOnCreature>(1));

        var provider = CreateProvider(accessor, catalog, teleportDefinitions, bonesToBananas, bonesToPeaches);
        var tab = provider.GetRequiredService<SpellBookTab>();
        tab.Initialize(widget);
        tab.OnOpen();
        return new OpenedSpellBook(character, clickHandlers, useOnCreatureHandlers, queuedTasks, bonesToBananas, bonesToPeaches, provider);
    }

    private static CombatSpellDto CreateDefinition(int buttonId, MagicBook book, int level) => new()
    {
        ButtonId = buttonId,
        SpellBook = book,
        RequiredLevel = level,
        RequiredRunes = [],
        RequiredRunesCounts = []
    };

    private static CombatSpellDto[] CreateDefinitions() =>
        Enumerable.Range(20, 20).Select(buttonId => new CombatSpellDto { ButtonId = buttonId, SpellBook = MagicBook.AncientBook, RequiredLevel = buttonId }).ToArray();

    private static ServiceProvider CreateProvider(
        ICharacterContextAccessor? accessor = null,
        ICombatSpellCatalog? catalog = null,
        IReadOnlyList<TeleportSpellDto>? teleportDefinitions = null,
        IBonesToBananas? bonesToBananas = null,
        IBonesToPeaches? bonesToPeaches = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_ => accessor ?? Substitute.For<ICharacterContextAccessor>());
        services.AddSingleton(_ => Substitute.For<IScopedGameMediator>());
        services.AddSingleton(_ => Substitute.For<IMagicService>());
        services.AddSingleton(_ => catalog ?? Substitute.For<ICombatSpellCatalog>());
        services.AddSingleton(_ => bonesToBananas ?? Substitute.For<IBonesToBananas>());
        services.AddSingleton(_ => bonesToPeaches ?? Substitute.For<IBonesToPeaches>());
        services.AddSingleton<ITeleportSpellCatalog>(_ =>
        {
            var teleportCatalog = Substitute.For<ITeleportSpellCatalog>();
            teleportCatalog.Teleports.Returns(teleportDefinitions ?? Array.Empty<TeleportSpellDto>());
            return teleportCatalog;
        });
        services.AddSingleton(_ => Substitute.For<IItemBuilder>());
        services.AddSingleton(_ => Substitute.For<IProjectileBuilder>());
        services.AddTransient<SpellBookTab>();
        return services.BuildServiceProvider();
    }
}
