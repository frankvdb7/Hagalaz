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
    HouseFurnitureConstructionService furniture) : IPlayerOwnedHouseService, IHouseFeatureService
{
    private readonly HashSet<ICharacter> _pending = new(ReferenceEqualityComparer.Instance);

    public bool CanPerformAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseStairDirection direction = HouseStairDirection.Automatic)
    {
        if (action == Leave)
            return visits.CanPerformLeaveAction(character, target, action);
        if (_pending.Contains(character))
            return false;

        return action switch
        {
            BuyHouse or Enter or EnterBuildingMode => visits.FindPortalPlan(character, target, action) is not null,
            BuildRoom or RemoveRoom => rooms.CanPerformAction(character, target, action, direction),
            ClimbStairs => visits.FindStairArrival(character, target, direction) is not null,
            RemoveFurniture => furniture.CanPerformAction(character, target, action),
            _ => false
        };
    }

    public IReadOnlyList<ConstructionFurnitureDefinition> FindFurnitureChoices(ICharacter character, IGameObject target, PlayerOwnedHouseAction action) =>
        _pending.Contains(character) ? [] : furniture.FindChoices(character, target, action);

    public void QueueAction(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseStairDirection direction = HouseStairDirection.Automatic)
    {
        switch (action)
        {
            case BuyHouse:
            case Enter:
            case EnterBuildingMode:
                SchedulePending(character, token => ExecutePortalActionAsync(character, target, action, token));
                break;
            case Leave:
                scheduler.Schedule(new RsTask(() => ExecuteLeave(character, target), 1));
                break;
            case ClimbStairs:
                scheduler.Schedule(new RsTask(() =>
                {
                    if (!_pending.Contains(character) && visits.FindStairArrival(character, target, direction) is { } destination)
                        character.Movement.Teleport(Teleport.Create(destination));
                }, 1));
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

    public void QueueFurnitureChoice(ICharacter character, IGameObject target, PlayerOwnedHouseAction action, ConstructionFurnitureKey recipeKey, bool descends = false)
    {
        if (action is BuildFurniture or UpgradeFurniture or MakeFlatpack or InstallFlatpack)
            SchedulePending(character, token => furniture.ExecuteChoiceAsync(character, target, action, recipeKey, descends, token));
    }

    public IReadOnlyList<HouseRoomOption> FindRoomOptions(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        HouseStairDirection direction = HouseStairDirection.Automatic) =>
        _pending.Contains(character) ? [] : rooms.FindOptions(character, target, action, direction);

    public bool IsInHouse(ICharacter character) => visits.IsInHouse(character);

    public IReadOnlyList<HousePortalFrameOption> FindPortalFrames(ICharacter character, IGameObject focus) =>
        _pending.Contains(character) ? [] : furniture.FindPortalFrames(character, focus);

    public TeleportSpellDto? FindPortalArrival(ICharacter character, IGameObject frame) =>
        _pending.Contains(character) ? null : furniture.FindPortalArrival(character, frame);

    public void QueuePortalDirection(ICharacter character, IGameObject focus, IGameObject frame, string destinationKey) =>
        SchedulePending(character, token => furniture.ExecutePortalDirectionAsync(character, focus, frame, destinationKey, token));

    public IReadOnlyList<int> FindStoredCostumeItems(ICharacter character, IGameObject target) =>
        _pending.Contains(character) ? [] : furniture.FindStoredCostumeItems(character, target);

    public void QueueStoreCostumeItem(ICharacter character, IGameObject target, int itemId) =>
        SchedulePending(character, token => furniture.ExecuteStoreCostumeItemAsync(character, target, itemId, token));

    public void QueueWithdrawCostumeItem(ICharacter character, IGameObject target, int itemId) =>
        SchedulePending(character, token => furniture.ExecuteWithdrawCostumeItemAsync(character, target, itemId, token));

    public ConstructionFurnitureDefinition? FindInstalledFurniture(ICharacter character, IGameObject target)
    {
        return visits.FindActiveVisitForTarget(character, target)?.Scene.FindFurnitureTarget(target)?.Recipe;
    }

    public bool? IsTelescopeBlocked(ICharacter character, IGameObject telescope) =>
        visits.FindActiveVisitForTarget(character, telescope)?.Scene.IsTelescopeBlocked(telescope);

    public double FindChapelOfferingMultiplier(ICharacter character, IGameObject altar) =>
        visits.FindActiveVisitForTarget(character, altar)?.Scene.FindChapelOfferingMultiplier(altar) ?? 0;

    private async Task ExecutePortalActionAsync(ICharacter character, IGameObject target, PlayerOwnedHouseAction action,
        CancellationToken token)
    {
        if (action == BuyHouse)
        {
            await PurchaseAsync(character, target, token);
            return;
        }

        if (!visits.HasActiveVisit(character))
            await visits.EnterAsync(character, target, action, token);
    }

    private async Task PurchaseAsync(ICharacter character, IGameObject target, CancellationToken token)
    {
        if (character is not IPlayerOwnedHouseOwner owner)
            return;
        var starterPosition = catalog.HouseContent.StarterRoomPosition;
        var starterRoom = new HouseRoomPlacement(new HouseRoomPosition(starterPosition.X, starterPosition.Y, starterPosition.Floor),
            catalog.HouseContent.StarterRoomKey.Value, 0, []);
        var proposedPlan = new PlayerOwnedHousePlan(PlayerOwnedHousePlan.CurrentVersion, starterRoom.Position, [starterRoom]);
        if (!await visits.CanPurchaseHouseAsync(character, target, proposedPlan, token))
            return;

        if (!construction.TryBuyHouse(character))
            return;

        owner.HousePlan = proposedPlan;
        await snapshots.CaptureAndWaitForCommitAsync(character, token);
        if (visits.IsCurrentCharacter(character))
            character.SendChatMessage("You bought a house. Use the portal to enter.");
    }

    private void ExecuteLeave(ICharacter character, IGameObject target)
    {
        if (visits.FindActiveVisitForTarget(character, target) is { } visit && visit.Scene.IsExit(target))
            visits.Close(visit);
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
