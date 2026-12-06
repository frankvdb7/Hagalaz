using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Services.GameWorld.Model.Creatures.Characters;
using static Hagalaz.Game.Abstractions.Services.PlayerOwnedHouseAction;

namespace Hagalaz.Services.GameWorld.Services;

internal sealed class PlayerOwnedHouseService(IConstructionSkillService construction, IConstructionCatalog catalog, CharacterSnapshotCommitter snapshots,
    IRsTaskService scheduler, HouseVisitService visits, HouseRoomConstructionService rooms,
    HouseFurnitureConstructionService furniture) : IPlayerOwnedHouseService
{
    private readonly HashSet<ICharacter> _pending = new(ReferenceEqualityComparer.Instance);

    public bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        if (action == Leave)
            return visits.CanPerformLeaveAction(character, target, action);
        if (_pending.Contains(character))
            return false;

        return action switch
        {
            BuyHouse when character is IPlayerOwnedHouseOwner owner =>
                visits.FindPurchasePlan(character, target, owner) is not null,
            Enter or EnterBuildingMode when character is IPlayerOwnedHouseOwner owner =>
                visits.CanPerformPortalAction(character, target, owner, action, pending: false),
            BuildRoom or RemoveRoom => rooms.CanPerformAction(character, target, action, pending: false),
            BuildFurniture or UpgradeFurniture or RemoveFurniture or InstallFlatpack or MakeFlatpack =>
                furniture.CanPerformAction(character, target, action, pending: false),
            _ => false
        };
    }

    public IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        _pending.Contains(character) ? [] : furniture.FindChoices(character, target, action, pending: false);

    public void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action)
    {
        switch (action)
        {
            case BuyHouse:
            case Enter:
            case EnterBuildingMode:
                SchedulePending(character, token => ExecutePortalActionAsync(character, target, action, token));
                break;
            case Leave:
                scheduler.Schedule(new RsAsyncTask(_ => ExecuteLeave(character, target)));
                break;
            case RemoveFurniture:
                SchedulePending(character, token => furniture.ExecuteRemoveAsync(character, target, token));
                break;
        }
    }

    public void QueueRoomAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, HouseRoomOption option)
    {
        if (action is BuildRoom or RemoveRoom)
            SchedulePending(character, token => rooms.ExecuteAsync(character, target, action, option, token));
    }

    public void QueueFurnitureChoice(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey)
    {
        if (action is BuildFurniture or UpgradeFurniture or MakeFlatpack or InstallFlatpack)
            SchedulePending(character, token => furniture.ExecuteChoiceAsync(character, target, action, recipeKey, token));
    }

    public IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        _pending.Contains(character) ? [] : rooms.FindOptions(character, target, action, pending: false);

    public bool IsInHouse(ICharacter character) => visits.IsInHouse(character);

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        return visits.FindActiveVisitForTarget(character, target)?.Scene.FindFurnitureTarget(target)?.Recipe;
    }

    private async Task ExecutePortalActionAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        CancellationToken token)
    {
        if (action == BuyHouse)
        {
            await PurchaseAsync(character, target, token);
            return;
        }

        if (!visits.HasActiveVisit(character))
            await visits.EnterAsync(character, target, action == EnterBuildingMode, token);
    }

    private async Task PurchaseAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner owner)
            return;

        var starterPosition = catalog.HouseContent.StarterRoomPosition;
        var starterRoom = new HouseRoomPlacement(new HouseRoomPosition(starterPosition.X, starterPosition.Y, starterPosition.Floor),
            catalog.HouseContent.StarterRoomKey.Value, 0, []);
        var proposedPlan = new PlayerOwnedHousePlan(PlayerOwnedHousePlan.CurrentVersion, starterRoom.Position, [starterRoom]);
        if (!await visits.CanPurchaseHouseAsync(character, target, owner, proposedPlan, token))
            return;

        if (!construction.TryBuyHouse(character))
            return;

        owner.HousePlan = proposedPlan;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrentCharacter(character))
            character.SendChatMessage("You bought a house. Use the portal to enter.");
    }

    private Task ExecuteLeave(ICharacter character, IGameObject target)
    {
        if (visits.FindActiveVisitForTarget(character, target) is { } visit && visit.Scene.IsExit(target))
            visits.Close(visit);
        return Task.CompletedTask;
    }

    private void SchedulePending(ICharacter character, Func<CancellationToken, Task> action) =>
        scheduler.Schedule(new RsAsyncTask(token => ExecutePendingAsync(character, token, action)));

    private async Task ExecutePendingAsync(ICharacter character, CancellationToken token, Func<CancellationToken, Task> action)
    {
        if (!_pending.Add(character))
            return;

        try
        {
            await action(token);
        }
        finally
        {
            _pending.Remove(character);
        }
    }
}
