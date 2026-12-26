using Hagalaz.Characters.Messages.Model;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Services.Characters.Services.Model;

namespace Hagalaz.Services.Characters.Tests;

[TestClass]
public class MappingTests
{
    [TestMethod]
    public void ToItemCollectionDto_PartitionsItemsByContainerTypeAndPreservesSlots()
    {
        var items = new List<Item>
        {
            new() { ItemId = 1, Count = 10, SlotId = 0, ContainerType = ItemContainerType.Bank, ExtraData = "b" },
            new() { ItemId = 2, Count = 20, SlotId = 1, ContainerType = ItemContainerType.Inventory },
            new() { ItemId = 3, Count = 30, SlotId = 2, ContainerType = ItemContainerType.FamiliarInventory },
            new() { ItemId = 4, Count = 40, SlotId = 3, ContainerType = ItemContainerType.Equipment },
            new() { ItemId = 5, Count = 50, SlotId = 4, ContainerType = ItemContainerType.Reward },
            new() { ItemId = 995, Count = 60, SlotId = 0, ContainerType = ItemContainerType.MoneyPouch }
        };

        var dto = CharacterMappings.ToItemCollectionDto(items);

        Assert.IsNotNull(dto);
        Assert.AreEqual(new ItemDto(1, 10, 0, "b"), dto.Bank.Single());
        Assert.AreEqual(new ItemDto(2, 20, 1, null), dto.Inventory.Single());
        Assert.AreEqual(new ItemDto(3, 30, 2, null), dto.FamiliarInventory.Single());
        Assert.AreEqual(new ItemDto(4, 40, 3, null), dto.Equipment.Single());
        Assert.AreEqual(new ItemDto(5, 50, 4, null), dto.Rewards.Single());
        Assert.AreEqual(new ItemDto(995, 60, 0, null), dto.MoneyPouch.Single());
    }

    [TestMethod]
    public void ToMusic_CombinesUnlockedTracksAndPlaylistFlags()
    {
        var music = new CharactersMusic { UnlockedMusic = "1,2,3" };
        var playlist = new CharactersMusicPlaylist { Playlist = "4,5", ShuffleToggled = 1, PlaylistToggled = 0 };

        var result = CharacterMappings.ToMusic(music, playlist);

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, result.UnlockedMusicIds);
        CollectionAssert.AreEqual(new[] { 4, 5 }, result.PlaylistMusicIds);
        Assert.IsTrue(result.IsShuffleToggled);
        Assert.IsFalse(result.IsPlaylistToggled);
    }

    [TestMethod]
    public void ApplyStatistics_UsesInvariantDecimalFormattingAndCheckedConversions()
    {
        var dto = new StatisticsDto(
            1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26,
            27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50,
            51, 52, 53, 54, 55, 56, [1, 2], [3], [true, false], [99], [1234.5, 6.25]);
        var entity = new CharactersStatistic();

        CharacterMappings.ApplyStatistics(dto, entity);

        Assert.AreEqual("1,0", entity.EnabledXpCounters);
        Assert.AreEqual("1234.5,6.25", entity.TargetSkillExperiences);
        Assert.AreEqual(56ul, entity.PlayTime);

        var overflowing = dto with { PlayTime = -1 };
        Assert.ThrowsExactly<OverflowException>(() => CharacterMappings.ApplyStatistics(overflowing, entity));
    }

    [TestMethod]
    public void ToItemAppearance_PreservesThreeModelsPerGenderAndParsesColours()
    {
        var entity = new CharactersItemsLook
        {
            ItemId = 4151,
            MaleWornModel1 = 1, MaleWornModel2 = 2, MaleWornModel3 = 3,
            FemaleWornModel1 = 4, FemaleWornModel2 = 5, FemaleWornModel3 = 6,
            ModelColours = "7,8",
            TextureColours = "9,10"
        };

        var result = CharacterMappings.ToItemAppearance(entity);

        Assert.AreEqual(4151, result.Id);
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, result.MaleModels);
        CollectionAssert.AreEqual(new[] { 4, 5, 6 }, result.FemaleModels);
        CollectionAssert.AreEqual(new[] { 7, 8 }, result.ModelColors);
        CollectionAssert.AreEqual(new[] { 9, 10 }, result.TextureColors);
    }

    [TestMethod]
    public void ToFarmingPatch_PreservesBoundaryIntMaxAndRejectsOverflow()
    {
        var ok = new CharactersFarmingPatch { PatchId = 1, CurrentCycleTicks = int.MaxValue };
        Assert.AreEqual(int.MaxValue, CharacterMappings.ToFarmingPatch(ok).CurrentCycleTicks);

        var overflow = new CharactersFarmingPatch { PatchId = 1, CurrentCycleTicks = (uint)int.MaxValue + 1 };
        Assert.ThrowsExactly<OverflowException>(() => CharacterMappings.ToFarmingPatch(overflow));
    }
}
