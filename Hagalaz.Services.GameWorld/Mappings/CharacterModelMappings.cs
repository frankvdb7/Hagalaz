using System;
using System.Globalization;
using System.Linq;
using Hagalaz.Authorization.Constants;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Authorization;
using Hagalaz.Game.Abstractions.Logic.Characters.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Features;
using Hagalaz.Services.GameWorld.Logic.Characters.Messages;
using Hagalaz.Services.GameWorld.Services.Model;
using OpenIddict.Abstractions;

namespace Hagalaz.Services.GameWorld;

internal static class CharacterModelMappings
{
    public static HydratedAppearanceDto ToHydrated(AppearanceDto? src)
    {
        if (src == null)
        {
            return null!;
        }

        var (gender, hairColor, torsoColor, legColor, feetColor, skinColor,
            hairLook, beardLook, torsoLook, armsLook, wristLook, legsLook, feetLook, displayTitle) = src;
        return new HydratedAppearanceDto
        {
            Gender = gender, HairColor = hairColor, TorsoColor = torsoColor,
            LegColor = legColor, FeetColor = feetColor, SkinColor = skinColor,
            HairLook = hairLook, BeardLook = beardLook, TorsoLook = torsoLook,
            ArmsLook = armsLook, WristLook = wristLook, LegsLook = legsLook,
            FeetLook = feetLook, DisplayTitle = (DisplayTitle)displayTitle
        };
    }

    public static AppearanceDto ToMessage(HydratedAppearanceDto? src) => src == null
        ? null!
        : new AppearanceDto(
        src.Gender, src.HairColor, src.TorsoColor, src.LegColor, src.FeetColor, src.SkinColor,
        src.HairLook, src.BeardLook, src.TorsoLook, src.ArmsLook, src.WristLook, src.LegsLook,
        src.FeetLook, (int)src.DisplayTitle);

    public static HydratedDetailsDto ToHydrated(DetailsDto? src) => src == null
        ? null!
        : new HydratedDetailsDto
    {
        CoordX = src.CoordX,
        CoordY = src.CoordY,
        CoordZ = src.CoordZ
    };

    public static DetailsDto ToMessage(HydratedDetailsDto? src) => src == null
        ? null!
        : new DetailsDto(src.CoordX, src.CoordY, src.CoordZ);

    public static HydratedStatisticsDto ToHydrated(StatisticsDto? src)
    {
        if (src == null)
        {
            return null!;
        }

        var (attackLevel, attackExp, defenceLevel, defenceExp, strengthLevel, strengthExp,
            constitutionLevel, constitutionExp, rangeLevel, rangeExp, prayerLevel, prayerExp,
            magicLevel, magicExp, cookingLevel, cookingExp, woodcuttingLevel, woodcuttingExp,
            fletchingLevel, fletchingExp, fishingLevel, fishingExp, firemakingLevel, firemakingExp,
            craftingLevel, craftingExp, smithingLevel, smithingExp, miningLevel, miningExp,
            herbloreLevel, herbloreExp, agilityLevel, agilityExp, thievingLevel, thievingExp,
            slayerLevel, slayerExp, farmingLevel, farmingExp, runecraftingLevel, runecraftingExp,
            constructionLevel, constructionExp, hunterLevel, hunterExp, summoningLevel, summoningExp,
            dungeoneeringLevel, dungeoneeringExp, lifePoints, prayerPoints, runEnergy, specialEnergy,
            poisonAmount, playTime, xpCounters, trackedXpCounters, enabledXpCounters,
            targetSkillLevels, targetSkillExperiences) = src;
        return new HydratedStatisticsDto
        {
            AttackLevel = attackLevel, AttackExp = attackExp, DefenceLevel = defenceLevel, DefenceExp = defenceExp,
            StrengthLevel = strengthLevel, StrengthExp = strengthExp, ConstitutionLevel = constitutionLevel, ConstitutionExp = constitutionExp,
            RangeLevel = rangeLevel, RangeExp = rangeExp, PrayerLevel = prayerLevel, PrayerExp = prayerExp,
            MagicLevel = magicLevel, MagicExp = magicExp, CookingLevel = cookingLevel, CookingExp = cookingExp,
            WoodcuttingLevel = woodcuttingLevel, WoodcuttingExp = woodcuttingExp, FletchingLevel = fletchingLevel, FletchingExp = fletchingExp,
            FishingLevel = fishingLevel, FishingExp = fishingExp, FiremakingLevel = firemakingLevel, FiremakingExp = firemakingExp,
            CraftingLevel = craftingLevel, CraftingExp = craftingExp, SmithingLevel = smithingLevel, SmithingExp = smithingExp,
            MiningLevel = miningLevel, MiningExp = miningExp, HerbloreLevel = herbloreLevel, HerbloreExp = herbloreExp,
            AgilityLevel = agilityLevel, AgilityExp = agilityExp, ThievingLevel = thievingLevel, ThievingExp = thievingExp,
            SlayerLevel = slayerLevel, SlayerExp = slayerExp, FarmingLevel = farmingLevel, FarmingExp = farmingExp,
            RunecraftingLevel = runecraftingLevel, RunecraftingExp = runecraftingExp, ConstructionLevel = constructionLevel, ConstructionExp = constructionExp,
            HunterLevel = hunterLevel, HunterExp = hunterExp, SummoningLevel = summoningLevel, SummoningExp = summoningExp,
            DungeoneeringLevel = dungeoneeringLevel, DungeoneeringExp = dungeoneeringExp,
            LifePoints = lifePoints, PrayerPoints = prayerPoints, RunEnergy = runEnergy, SpecialEnergy = specialEnergy,
            PoisonAmount = poisonAmount, PlayTime = playTime,
            XpCounters = xpCounters, TrackedXpCounters = trackedXpCounters, EnabledXpCounters = enabledXpCounters,
            TargetSkillLevels = targetSkillLevels, TargetSkillExperiences = targetSkillExperiences
        };
    }

    public static StatisticsDto ToMessage(HydratedStatisticsDto? src) => src == null
        ? null!
        : new StatisticsDto(
        src.AttackLevel, Convert.ToInt32(src.AttackExp), src.DefenceLevel, Convert.ToInt32(src.DefenceExp), src.StrengthLevel, Convert.ToInt32(src.StrengthExp),
        src.ConstitutionLevel, Convert.ToInt32(src.ConstitutionExp), src.RangeLevel, Convert.ToInt32(src.RangeExp), src.PrayerLevel, Convert.ToInt32(src.PrayerExp),
        src.MagicLevel, Convert.ToInt32(src.MagicExp), src.CookingLevel, Convert.ToInt32(src.CookingExp), src.WoodcuttingLevel, Convert.ToInt32(src.WoodcuttingExp),
        src.FletchingLevel, Convert.ToInt32(src.FletchingExp), src.FishingLevel, Convert.ToInt32(src.FishingExp), src.FiremakingLevel, Convert.ToInt32(src.FiremakingExp),
        src.CraftingLevel, Convert.ToInt32(src.CraftingExp), src.SmithingLevel, Convert.ToInt32(src.SmithingExp), src.MiningLevel, Convert.ToInt32(src.MiningExp),
        src.HerbloreLevel, Convert.ToInt32(src.HerbloreExp), src.AgilityLevel, Convert.ToInt32(src.AgilityExp), src.ThievingLevel, Convert.ToInt32(src.ThievingExp),
        src.SlayerLevel, Convert.ToInt32(src.SlayerExp), src.FarmingLevel, Convert.ToInt32(src.FarmingExp), src.RunecraftingLevel, Convert.ToInt32(src.RunecraftingExp),
        src.ConstructionLevel, Convert.ToInt32(src.ConstructionExp), src.HunterLevel, Convert.ToInt32(src.HunterExp), src.SummoningLevel, Convert.ToInt32(src.SummoningExp),
        src.DungeoneeringLevel, Convert.ToInt32(src.DungeoneeringExp), src.LifePoints, src.PrayerPoints, src.RunEnergy,
        src.SpecialEnergy, src.PoisonAmount, src.PlayTime, src.XpCounters?.ToArray()!, src.TrackedXpCounters?.ToArray()!,
        src.EnabledXpCounters?.ToArray()!, src.TargetSkillLevels?.ToArray()!, src.TargetSkillExperiences?.ToArray()!);

    public static HydratedItemCollectionDto ToHydrated(ItemCollectionDto? src) => src == null
        ? null!
        : new HydratedItemCollectionDto
    {
        Bank = src.Bank.Select(ToHydrated).ToList(), Inventory = src.Inventory.Select(ToHydrated).ToList(),
        FamiliarInventory = src.FamiliarInventory.Select(ToHydrated).ToList(), Equipment = src.Equipment.Select(ToHydrated).ToList(),
        Rewards = src.Rewards.Select(ToHydrated).ToList(), MoneyPouch = src.MoneyPouch.Select(ToHydrated).ToList()
    };

    public static ItemCollectionDto ToMessage(HydratedItemCollectionDto? src) => src == null
        ? null!
        : new ItemCollectionDto
    {
        Bank = src.Bank.Select(ToMessage).ToList(), Inventory = src.Inventory.Select(ToMessage).ToList(),
        FamiliarInventory = src.FamiliarInventory.Select(ToMessage).ToList(), Equipment = src.Equipment.Select(ToMessage).ToList(),
        Rewards = src.Rewards.Select(ToMessage).ToList(), MoneyPouch = src.MoneyPouch.Select(ToMessage).ToList()
    };

    public static HydratedItemDto ToHydrated(ItemDto src) => new(src.ItemId, src.Count, src.SlotId, src.ExtraData);

    public static ItemDto ToMessage(HydratedItemDto src) => new(src.ItemId, src.Count, src.SlotId, src.ExtraData);

    public static HydratedFamiliarDto? ToHydrated(FamiliarDto? src) => src == null
        ? null
        : new HydratedFamiliarDto
        {
            FamiliarId = src.FamiliarId,
            SpecialMovePoints = src.SpecialMovePoints,
            IsUsingSpecialMove = src.IsUsingSpecialMove,
            TicksRemaining = src.TicksRemaining
        };

    public static FamiliarDto? ToMessage(HydratedFamiliarDto? src) => src == null
        ? null
        : new FamiliarDto(src.FamiliarId, src.SpecialMovePoints, src.IsUsingSpecialMove, src.TicksRemaining);

    public static HydratedMusicDto ToHydrated(MusicDto? src) => src == null
        ? null!
        : new HydratedMusicDto(
        src.UnlockedMusicIds, src.PlaylistMusicIds, src.IsPlaylistToggled, src.IsShuffleToggled);

    public static MusicDto ToMessage(HydratedMusicDto? src) => src == null
        ? null!
        : new MusicDto(
        src.UnlockedMusicIds, src.PlaylistMusicIds, src.IsPlaylistToggled, src.IsShuffleToggled);

    public static HydratedFarmingDto ToHydrated(FarmingDto? src) => src == null
        ? null!
        : new HydratedFarmingDto
    {
        Patches = src.Patches
            .Select(p => new HydratedFarmingDto.PatchDto
            {
                Id = p.Id,
                SeedId = p.SeedId,
                CurrentCycle = p.CurrentCycle,
                CurrentCycleTicks = p.CurrentCycleTicks,
                ProductCount = p.ProductCount,
                Condition = (PatchCondition)p.Condition
            })
            .ToList()
    };

    public static FarmingDto ToMessage(HydratedFarmingDto? src) => src == null
        ? null!
        : new FarmingDto
    {
        Patches = src.Patches
            .Select(p => new FarmingDto.PatchDto
            {
                Id = p.Id,
                SeedId = p.SeedId,
                CurrentCycle = p.CurrentCycle,
                CurrentCycleTicks = p.CurrentCycleTicks,
                ProductCount = p.ProductCount,
                Condition = (int)p.Condition
            })
            .ToList()
    };

    public static HydratedSlayerDto ToHydrated(SlayerDto? src) => src == null
        ? null!
        : new HydratedSlayerDto
    {
        Task = src.Task == null
            ? null
            : new HydratedSlayerDto.SlayerTaskDto { Id = src.Task.Id, KillCount = src.Task.KillCount }
    };

    public static SlayerDto ToMessage(HydratedSlayerDto? src) => src == null
        ? null!
        : new SlayerDto
    {
        Task = src.Task == null
            ? null
            : new SlayerDto.SlayerTaskDto { Id = src.Task.Id, KillCount = src.Task.KillCount }
    };

    public static HydratedNotesDto ToHydrated(NotesDto? src) => src == null
        ? null!
        : new HydratedNotesDto
    {
        Notes = src.Notes
            .Select(n => new HydratedNotesDto.NoteDto { Id = n.Id, Color = n.Color, Text = n.Text })
            .ToList()
    };

    public static NotesDto ToMessage(HydratedNotesDto? src) => src == null
        ? null!
        : new NotesDto
    {
        Notes = src.Notes
            .Select(n => new NotesDto.NoteDto { Id = n.Id, Color = n.Color, Text = n.Text })
            .ToList()
    };

    public static HydratedProfileDto ToHydrated(ProfileDto? src) => src == null
        ? null!
        : new HydratedProfileDto { JsonData = src.JsonData };

    public static ProfileDto ToMessage(HydratedProfileDto? src) => src == null
        ? null!
        : new ProfileDto { JsonData = src.JsonData };

    public static HydratedItemAppearanceCollectionDto ToHydrated(ItemAppearanceCollectionDto? src) => src == null
        ? null!
        : new HydratedItemAppearanceCollectionDto { Appearances = src.Appearances.Select(ToHydratedAppearance).ToList() };

    public static ItemAppearanceCollectionDto ToMessage(HydratedItemAppearanceCollectionDto? src) => src == null
        ? null!
        : new ItemAppearanceCollectionDto { Appearances = src.Appearances.Select(ToMessageAppearance).ToList() };

    private static HydratedItemAppearanceDto ToHydratedAppearance(ItemAppearanceDto a) => new()
    {
        Id = a.Id, MaleModels = a.MaleModels, FemaleModels = a.FemaleModels,
        ModelColors = a.ModelColors, TextureColors = a.TextureColors
    };

    private static ItemAppearanceDto ToMessageAppearance(HydratedItemAppearanceDto a) => new()
    {
        Id = a.Id, MaleModels = a.MaleModels?.ToArray()!, FemaleModels = a.FemaleModels?.ToArray()!,
        ModelColors = a.ModelColors?.ToArray()!, TextureColors = a.TextureColors?.ToArray()!
    };

    public static HydratedStateDto ToHydrated(StateDto? src) => src == null
        ? null!
        : new HydratedStateDto
    {
        StatesEx = src.StatesEx
            .Select(s => new HydratedStateDto.HydratedStateExDto { Id = s.Id, TicksLeft = s.TicksLeft })
            .ToList()
    };

    public static StateDto ToMessage(HydratedStateDto? src) => src == null
        ? null!
        : new StateDto
    {
        StatesEx = src.StatesEx
            .Select(s => new StateDto.StateExDto { Id = s.Id, TicksLeft = s.TicksLeft })
            .ToList()
    };

    public static CharacterModel ToCharacterModel(CharacterHydrated hydrated, AuthenticationProperties authenticationProperties) => new()
    {
        Appearance = hydrated.Appearance,
        Details = hydrated.Details,
        Statistics = hydrated.Statistics,
        ItemCollection = hydrated.ItemCollection,
        Familiar = hydrated.Familiar,
        Music = hydrated.Music,
        Farming = hydrated.Farming,
        Slayer = hydrated.Slayer,
        Notes = hydrated.Notes,
        Profile = hydrated.Profile,
        ItemAppearanceCollection = hydrated.ItemAppearanceCollection,
        State = hydrated.State,
        SnapshotRevision = hydrated.SnapshotRevision,
        HousePlan = hydrated.HousePlan,
        Claims = ToHydratedClaims(authenticationProperties)
    };

    public static HydratedClaims ToHydratedClaims(AuthenticationProperties src) => new()
    {
        Permissions = src.GetClaimList<string>(OpenIddictConstants.Claims.Role)
            .Select(PermissionHelpers.ParseRole)
            .Aggregate(Permission.Standard, (permissions, permission) => permissions | permission),
        PreviousDisplayName = src.GetClaim<string?>(Claims.PreviousPreferredUsername),
        LastLogin = src.GetClaim<string>(Claims.LastLogin) is { Length: > 0 } lastLogin
            ? DateTimeOffset.Parse(lastLogin, CultureInfo.InvariantCulture)
            : default,
        UserName = src.GetClaim<string>(OpenIddictConstants.Claims.Username)!,
        DisplayName = src.GetClaim<string>(OpenIddictConstants.Claims.PreferredUsername)!
    };
}
