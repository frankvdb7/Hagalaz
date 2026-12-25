using System.Globalization;
using System.Linq;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Logic.Skills;
using Hagalaz.Utilities;

namespace Hagalaz.Services.GameWorld;

internal static class SkillsMappings
{
    public static int[] ParseInts(string list) =>
        Split(list).Select(value => int.Parse(value, CultureInfo.InvariantCulture)).ToArray();

    public static double[] ParseDoubles(string list) =>
        Split(list).Select(value => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();

    private static string[] Split(string list) =>
        list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static Location ToLocation(string coordinates)
    {
        var values = StringUtilities.SelectIntFromString(coordinates).ToArray();
        return Location.Create(values[0], values[1], values[2]);
    }

    public static PotionDto ToPotionDto(SkillsHerblorePotionDefinition src) => new()
    {
        PotionId = src.PotionId,
        Kind = (PotionKind)src.Kind,
        UnfinishedPotionId = src.UnfinishedPotionId,
        RequiredLevel = src.RequiredLevel,
        Experience = (double)src.Experience,
        PrimaryItemIds = ParseInts(src.PrimaryItemIds),
        SecondaryItemIds = ParseInts(src.SecondaryItemIds),
        SecondaryItemCount = src.SecondaryItemCount
    };

    public static FletchingDto ToFletchingDto(SkillsFletchingDefinition src) => new()
    {
        ResourceId = src.ResourceId,
        ToolId = src.ToolId,
        Category = (FletchingCategory)src.Category,
        ProductIds = ParseInts(src.ProductIds),
        ProductCounts = ParseInts(src.ProductCounts),
        ProductExperiences = ParseDoubles(src.ProductExperiences),
        RequiredLevels = ParseInts(src.RequiredLevels),
        AnimationId = src.AnimationId ?? -1
    };

    public static CombatSpellDto ToCombatSpellDto(
        int buttonId,
        string spellBook,
        int baseDamage,
        decimal baseExperience,
        int projectileId,
        int castAnimationId,
        int castGraphicId,
        int endGraphicId,
        int autocastConfig,
        int requiredLevel,
        string requiredRunes,
        string requiredRunesCounts) => new()
    {
        ButtonId = buttonId,
        SpellBook = spellBook switch
        {
            "AncientBook" => MagicBook.AncientBook,
            "LunarBook" => MagicBook.LunarBook,
            "DungeoneeringBook" => MagicBook.DungeoneeringBook,
            _ => MagicBook.StandardBook
        },
        BaseDamage = baseDamage,
        BaseExperience = (double)baseExperience,
        ProjectileId = projectileId,
        CastAnimationId = castAnimationId,
        CastGraphicId = castGraphicId,
        EndGraphicId = endGraphicId,
        AutoCastConfig = autocastConfig,
        RequiredLevel = requiredLevel,
        RequiredRunes = StringUtilities.SelectIntFromString(requiredRunes).Cast<RuneType>().ToArray(),
        RequiredRunesCounts = StringUtilities.SelectIntFromString(requiredRunesCounts).ToArray()
    };

    public static SlayerTaskDefinition ToSlayerTaskDefinition(SkillsSlayerTaskDefinition src) => new()
    {
        Id = src.Id,
        LevelRequirement = src.LevelRequirement,
        CombatLevelRequirement = src.CombatRequirement,
        MinimumCount = src.MinimumCount,
        MaximumCount = src.MaximumCount,
        Probability = 0,
        Always = false,
        Name = src.Name,
        SlayerMasterId = src.SlayerMasterId,
        CoinCount = Convert.ToInt32(src.CoinCount),
        NpcIds = StringUtilities.SelectIntFromString(src.NpcIds).ToArray()
    };

    public static SlayerMasterTable ToSlayerMasterTable(SkillsSlayerMasterDefinition src)
    {
        var table = new SlayerMasterTable
        {
            Id = src.NpcId,
            BaseSlayerRewardPoints = Convert.ToInt32(src.BaseSlayerRewardPoints),
            Name = src.Name,
            Entries = []
        };
        foreach (var entry in src.SkillsSlayerTaskDefinitions)
        {
            table.AddEntry(ToSlayerTaskDefinition(entry));
        }
        table.AddModifier(new SlayerTaskModifier());
        return table;
    }

    public static FishingSpotTable ToFishingSpotTable(SkillsFishingSpotDefinition src)
    {
        var table = new FishingSpotTable
        {
            Id = Convert.ToInt32(src.Id),
            Name = "Fishing spot",
            RequiredTool = ToFishingToolDto(src.Tool),
            BaitId = src.BaitId ?? 0,
            NpcIds = src.SkillsFishingSpotNpcDefinitions.Select(n => (int)n.NpcId).ToHashSet(),
            MinimumLevel = src.MinimumLevel,
            ExhaustChance = (double)src.ExhaustChance,
            BaseCatchChance = (double)src.BaseCatchChance,
            ClickType = Enum.Parse<NpcClickType>(src.ClickType),
            RespawnTime = (double)src.RespawnTime,
            Entries = []
        };
        foreach (var entry in src.SkillsFishingFishDefinitions)
        {
            table.AddEntry(new FishingLoot
            {
                RequiredLevel = entry.RequiredLevel,
                Probability = (double)entry.Probability,
                FishingExperience = (double)entry.Experience,
                Id = entry.ItemId
            });
        }
        table.AddModifier(new FishingLootModifier { RequiredLevel = src.MinimumLevel });
        return table;
    }

    public static FishingToolDto ToFishingToolDto(SkillsFishingToolDefinition src) => new()
    {
        ItemId = src.ItemId,
        CastAnimationId = src.CastAnimationId ?? -1,
        FishAnimationId = src.FishAnimationId
    };
}
