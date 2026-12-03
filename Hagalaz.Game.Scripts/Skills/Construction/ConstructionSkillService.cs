using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class ConstructionSkillService(IItemBuilder items, ILogger<ConstructionSkillService> logger) : IConstructionSkillService
{
    private static readonly int[] PlotLevels = [1, 15, 30, 45, 60];
    private static readonly int[] RoomLevels = [1, 38, 44, 50, 56, 62, 68, 74, 80, 86, 92, 96, 99];

    public int HousePrice => 1000;

    public bool CanAddRoom(ICharacter character, int x, int y, int roomCount)
    {
        var level = character.Statistics.GetSkillLevel(StatisticsConstants.Construction);
        var width = 2 + PlotLevels.Count(required => required <= level);
        var start = (7 - width) / 2;
        return x >= start && x < start + width && y >= start && y < start + width &&
            roomCount < 19 + RoomLevels.Count(required => required <= level);
    }

    public bool TryBuyHouse(ICharacter character, Action applyLayout) => TrySpendCoins(character, 1, HousePrice, applyLayout);

    public bool TryBuildRoom(ICharacter character, ConstructionRoomDefinition room, Action applyLayout) =>
        TrySpendCoins(character, room.RequiredLevel, room.CoinCost, applyLayout);

    public bool TryBuildChair(ICharacter character, ConstructionChairDefinition chair, Action applyLayout)
    {
        if (!HasLevel(character, chair.RequiredLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
        var inventory = character.Inventory.Items;
        if (!inventory.Contains(chair.HammerItemId) || !inventory.Contains(chair.SawItemId) ||
            !character.Inventory.TryRemoveItemExact(items.Create().WithId(chair.PlankItemId).WithCount(chair.PlankCount).Build()))
            return false;

        var nailsRemaining = chair.NailCount;
        foreach (var nailId in chair.NailItemIds)
        {
            var count = Math.Min(nailsRemaining, inventory.GetCountById(nailId));
            if (count > 0 && !character.Inventory.TryRemoveItemExact(items.Create().WithId(nailId).WithCount(count).Build()))
                return false;
            nailsRemaining -= count;
            if (nailsRemaining == 0)
                break;
        }
        if (nailsRemaining != 0)
            return false;

        Commit(transaction, character);
        applyLayout();
        character.Statistics.AddExperience(StatisticsConstants.Construction, chair.BaseExperience);
        return true;
    }

    private bool TrySpendCoins(ICharacter character, int requiredLevel, int cost, Action applyLayout)
    {
        if (!HasLevel(character, requiredLevel))
            return false;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory, character.MoneyPouch);
        if (!character.MoneyPouch.TryRemoveExact(cost))
            return false;

        Commit(transaction, character);
        applyLayout();
        return true;
    }

    private static bool HasLevel(ICharacter character, int requiredLevel) =>
        character.Statistics.GetSkillLevel(StatisticsConstants.Construction) >= requiredLevel;

    private void Commit(ItemContainerTransaction transaction, ICharacter character)
    {
        try
        {
            transaction.Commit();
        }
        catch (Exception exception) when (exception is ItemContainerPostCommitCompletionException or ItemContainerPostCommitPublicationException)
        {
            logger.LogWarning(exception, "House material debit committed but an inventory notification failed for {MasterId}", character.MasterId);
        }
    }
}
