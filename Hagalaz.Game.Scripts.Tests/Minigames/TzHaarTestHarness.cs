using System.Runtime.CompilerServices;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.Dialogues;
using Hagalaz.Game.Scripts.Model.Widgets;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Minigames;

internal sealed class TzHaarCharacterFixture
{
    public ICharacter Character { get; }
    public IInventoryContainer Inventory { get; }
    public IMovement Movement { get; }
    public IWidgetContainer Widgets { get; }
    public IConfigurations Configurations { get; }
    public IProfile Profile { get; }
    public ICreatureCombat Combat { get; }
    public IServiceProvider Services { get; }
    public List<(int ItemId, int Count)> BuiltItems { get; } = [];
    public List<ILocation> GroundItemLocations { get; } = [];
    public List<ILocation> Teleports { get; } = [];
    public List<DialogueScript> OpenedDialogues { get; } = [];
    public List<string> ChatMessages { get; } = [];

    public TzHaarCharacterFixture(bool addItemSucceeds = true, bool isScreenFixed = true, ILocation? location = null)
    {
        Character = Substitute.For<ICharacter>();
        Inventory = Substitute.For<IInventoryContainer>();
        Movement = Substitute.For<IMovement>();
        Widgets = Substitute.For<IWidgetContainer>();
        Configurations = Substitute.For<IConfigurations>();
        Profile = Substitute.For<IProfile>();
        Combat = Substitute.For<ICreatureCombat>();
        var client = Substitute.For<IGameClient>();
        client.IsScreenFixed.Returns(isScreenFixed);

        Character.DisplayName.Returns("JalYt");
        Character.Location.Returns(location ?? Location.Create(4461, 5181, 0, 0));
        Character.Inventory.Returns(Inventory);
        Character.Movement.Returns(Movement);
        Character.Widgets.Returns(Widgets);
        Character.Configurations.Returns(Configurations);
        Character.Profile.Returns(Profile);
        Character.Combat.Returns(Combat);
        Character.GameClient.Returns(client);

        Inventory.AddItem(Arg.Any<IItem>()).Returns(addItemSucceeds);
        Movement.When(m => m.Teleport(Arg.Any<ITeleport>()))
            .Do(call => Teleports.Add(call.Arg<ITeleport>()!.Location));
        Widgets.When(w => w.OpenDialogue(Arg.Any<IDialogueScript>(), Arg.Any<bool>()))
            .Do(call => OpenedDialogues.Add((DialogueScript)call.Arg<IDialogueScript>()!));
        Character.When(c => c.SendChatMessage(Arg.Any<string>(), Arg.Any<ChatMessageType>(), Arg.Any<string?>()))
            .Do(call => ChatMessages.Add(call.ArgAt<string>(0)));

        var itemOptional = Substitute.For<IItemOptional>();
        var itemId = Substitute.For<IItemId>();
        var itemBuilder = Substitute.For<IItemBuilder>();
        var currentItemId = 0;
        var currentCount = 0;
        itemBuilder.Create().Returns(itemId);
        itemId.WithId(Arg.Do<int>(id => currentItemId = id)).Returns(itemOptional);
        itemOptional.WithCount(Arg.Do<int>(count => currentCount = count)).Returns(itemOptional);
        itemOptional.Build().Returns(_ =>
        {
            BuiltItems.Add((currentItemId, currentCount));
            var item = Substitute.For<IItem>();
            item.Id.Returns(currentItemId);
            item.Count.Returns(currentCount);
            return item;
        });

        var groundBuilder = Substitute.For<IGroundItemBuilder>();
        var groundItem = Substitute.For<IGroundItemOnGround>();
        var groundLocation = Substitute.For<IGroundItemLocation>();
        var groundOptional = Substitute.For<IGroundItemOptional>();
        groundBuilder.Create().Returns(groundItem);
        groundItem.WithItem(Arg.Any<IItem>()).Returns(groundLocation);
        groundLocation.WithLocation(Arg.Do<ILocation>(loc => GroundItemLocations.Add(loc))).Returns(groundOptional);
        groundOptional.WithOwner(Arg.Any<ICharacter>()).Returns(groundOptional);

        Services = Substitute.For<IServiceProvider>();
        Services.GetService(typeof(IItemBuilder)).Returns(itemBuilder);
        Services.GetService(typeof(IGroundItemBuilder)).Returns(groundBuilder);
        Services.GetService(typeof(StartDialogue)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(StartDialogue)));
        Services.GetService(typeof(JadDialogue)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(JadDialogue)));
        Services.GetService(typeof(WinDialogue)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(WinDialogue)));
        Services.GetService(typeof(LoseDialogue)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(LoseDialogue)));
        Services.GetService(typeof(QuitDialogue)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(QuitDialogue)));
        Services.GetService(typeof(DefaultWidgetScript)).Returns(RuntimeHelpers.GetUninitializedObject(typeof(DefaultWidgetScript)));
        Character.ServiceProvider.Returns(Services);
    }
}

internal sealed class TzHaarNpcSpawnTracker
{
    public INpcBuilder Builder { get; }
    public List<(int Id, ILocation Location, INpcHandle Handle, INpc Npc)> Spawns { get; } = [];

    public TzHaarNpcSpawnTracker()
    {
        Builder = Substitute.For<INpcBuilder>();
        Builder.Create().Returns(_ =>
        {
            var idStep = Substitute.For<INpcId>();
            var locStep = Substitute.For<INpcLocation>();
            var optional = Substitute.For<INpcOptional>();
            var npcId = 0;
            ILocation location = Location.Create(0, 0, 0, 0);

            idStep.WithId(Arg.Do<int>(id => npcId = id)).Returns(locStep);
            locStep.WithLocation(Arg.Do<ILocation>(loc => location = loc)).Returns(optional);
            optional.WithScript(Arg.Any<Type>(), Arg.Any<Action<INpcScript>>()).Returns(optional);
            optional.Spawn().Returns(_ =>
            {
                var npc = Substitute.For<INpc>();
                var appearance = Substitute.For<INpcAppearance>();
                appearance.CompositeID.Returns(npcId);
                npc.Appearance.Returns(appearance);
                npc.Location.Returns(location);
                var handle = Substitute.For<INpcHandle>();
                handle.Npc.Returns(npc);
                Spawns.Add((npcId, location, handle, npc));
                return handle;
            });

            return idStep;
        });
    }
}
