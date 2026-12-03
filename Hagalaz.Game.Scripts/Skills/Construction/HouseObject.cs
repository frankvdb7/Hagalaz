using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.GameObjects;
using Hagalaz.Game.Scripts.Model.Widgets;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Game.Scripts.Skills.Construction;

[GameObjectScriptMetaData([15478, 13405, 15313, 15314, 15410, 15411, 15412, 13581, 13582, 13583, 13584, 13585, 13586, 13587])]
public sealed class HouseObject(IPlayerOwnedHouseService houses, IConstructionCatalog catalog, IConstructionSkillService construction) : GameObjectScript
{
    protected override void Initialize() { }

    public override void OnCharacterClickPerform(ICharacter clicker, GameObjectClickType clickType)
    {
        switch (houses.FindAction(clicker, Owner, clickType))
        {
            case BuyHouse:
                Offer(clicker, ($"Buy a house for {construction.HousePrice:N0} coins", BuyHouse));
                break;
            case Enter:
                Offer(clicker, ("Enter your house", Enter), ("Enter in building mode", EnterBuildingMode));
                break;
            case BuildRoom:
                OfferRooms(clicker, Owner, BuildRoom, houses.FindRoomOptions(clicker, Owner, BuildRoom));
                break;
            case BuildChair:
                OfferChairs(clicker);
                break;
            case RemoveChair:
                Offer(clicker, ("Remove the chair", RemoveChair));
                break;
            case Leave:
                var target = Owner;
                var roomOptions = houses.FindRoomOptions(clicker, target, RemoveRoom);
                if (roomOptions.Count == 0)
                    houses.Confirm(clicker, target, Leave);
                else
                    OfferChoices(clicker, target, [("Leave your house", () => houses.Confirm(clicker, target, Leave)),
                        ("Remove a room", () => OfferRooms(clicker, target, RemoveRoom, roomOptions))]);
                break;
            default:
                base.OnCharacterClickPerform(clicker, clickType);
                break;
        }
    }

    private void OfferRooms(ICharacter clicker, IGameObject target, PlayerOwnedHouseAction action, IReadOnlyList<HouseRoomOption> rooms, int offset = 0)
    {
        if (rooms.Count == 0)
        {
            clicker.SendChatMessage("No rooms fit here at your current plot size.");
            return;
        }

        const int pageSize = 3;
        var choices = rooms.Skip(offset).Take(pageSize)
            .Select(room => (Label(room, action), (Action)(() => houses.ConfirmRoom(clicker, target, action, room)))).ToList();
        if (rooms.Count > pageSize)
        {
            var next = offset + pageSize < rooms.Count ? offset + pageSize : 0;
            choices.Add((next == 0 ? "First page" : "Next page", () => OfferRooms(clicker, target, action, rooms, next)));
        }

        OfferChoices(clicker, target, choices);
    }

    private string Label(HouseRoomOption option, PlayerOwnedHouseAction action)
    {
        var room = catalog.Rooms.Single(room => room.Key == option.RoomKey);
        return action == RemoveRoom ? $"{room.Name} ({option.X}, {option.Y})" :
            $"{room.Name}, {option.Rotation * 90}° (level {room.RequiredLevel}, {room.CoinCost} coins)";
    }

    private void OfferChairs(ICharacter clicker)
    {
        var target = Owner;
        var dialogue = clicker.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
        dialogue.ProductIds = catalog.Chairs.Select(chair => chair.PreviewItemId).ToArray();
        dialogue.Options = InteractiveDialogueOptions.Make;
        dialogue.Info = "Choose a chair to build.";
        dialogue.PerformMakeProductCallback = (productId, count) =>
        {
            if (count == 1)
                houses.Confirm(clicker, target, BuildChair, productId);
            return true;
        };
        dialogue.SetMaxCount(1, false);
        dialogue.SetCurrentCount(1, false);
        InteractiveDialogueScript.OpenInteractiveDialogue(clicker, dialogue);
    }

    private void Offer(ICharacter clicker, params (string Text, PlayerOwnedHouseAction Action)[] options)
    {
        var target = Owner;
        OfferChoices(clicker, target, options.Select(option => (option.Text, (Action)(() => houses.Confirm(clicker, target, option.Action)))));
    }

    private static void OfferChoices(ICharacter clicker, IGameObject target, IEnumerable<(string Text, Action Run)> options)
    {
        var dialogue = clicker.ServiceProvider.GetRequiredService<DefaultDialogueScript>();
        if (!clicker.Widgets.OpenDialogue(dialogue, false, target))
            return;

        var choices = options.ToArray();
        const string cancel = "Cancel";
        var open = true;
        dialogue.AttachDialogueOptionClickHandler(cancel, (_, _) =>
        {
            open = false;
            clicker.Widgets.CloseChatboxOverlay();
            return false;
        });
        foreach (var (text, run) in choices)
        {
            dialogue.AttachDialogueOptionClickHandler(text, (_, _) =>
            {
                if (!open)
                    return false;

                open = false;
                clicker.Widgets.CloseChatboxOverlay();
                run();
                return false;
            });
        }
        dialogue.DefaultOptionDialogue([..choices.Select(option => option.Text), cancel]);
    }
}
