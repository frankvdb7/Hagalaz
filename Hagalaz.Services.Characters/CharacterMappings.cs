using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Services.Characters.Model;
using Hagalaz.Services.Characters.Services.Model;
using Hagalaz.Utilities;

namespace Hagalaz.Services.Characters
{
    internal static class CharacterMappings
    {
        public static readonly Expression<Func<CharactersStatistic, CharacterStatisticCollectionDto>> ProjectStatisticCollection =
            src => new CharacterStatisticCollectionDto
            {
                DisplayName = src.Master.DisplayName,
                Statistics = new List<CharacterStatisticDetailDto>
                {
                    new() { Type = CharacterStatisticType.Attack, Level = src.AttackLevel, Experience = src.AttackExp },
                    new() { Type = CharacterStatisticType.Defence, Level = src.DefenceLevel, Experience = src.DefenceExp },
                    new() { Type = CharacterStatisticType.Strength, Level = src.StrengthLevel, Experience = src.StrengthExp },
                    new() { Type = CharacterStatisticType.Constitution, Level = src.ConstitutionLevel, Experience = src.ConstitutionExp },
                    new() { Type = CharacterStatisticType.Range, Level = src.RangeLevel, Experience = src.RangeExp },
                    new() { Type = CharacterStatisticType.Prayer, Level = src.PrayerLevel, Experience = src.PrayerExp },
                    new() { Type = CharacterStatisticType.Magic, Level = src.MagicLevel, Experience = src.MagicExp },
                    new() { Type = CharacterStatisticType.Cooking, Level = src.CookingLevel, Experience = src.CookingExp },
                    new() { Type = CharacterStatisticType.Woodcutting, Level = src.WoodcuttingLevel, Experience = src.WoodcuttingExp },
                    new() { Type = CharacterStatisticType.Fletching, Level = src.FletchingLevel, Experience = src.FletchingExp },
                    new() { Type = CharacterStatisticType.Fishing, Level = src.FishingLevel, Experience = src.FishingExp },
                    new() { Type = CharacterStatisticType.Firemaking, Level = src.FiremakingLevel, Experience = src.FiremakingExp },
                    new() { Type = CharacterStatisticType.Crafting, Level = src.CraftingLevel, Experience = src.CraftingExp },
                    new() { Type = CharacterStatisticType.Smithing, Level = src.SmithingLevel, Experience = src.SmithingExp },
                    new() { Type = CharacterStatisticType.Mining, Level = src.MiningLevel, Experience = src.MiningExp },
                    new() { Type = CharacterStatisticType.Herblore, Level = src.HerbloreLevel, Experience = src.HerbloreExp },
                    new() { Type = CharacterStatisticType.Agility, Level = src.AgilityLevel, Experience = src.AgilityExp },
                    new() { Type = CharacterStatisticType.Thieving, Level = src.ThievingLevel, Experience = src.ThievingExp },
                    new() { Type = CharacterStatisticType.Slayer, Level = src.SlayerLevel, Experience = src.SlayerExp },
                    new() { Type = CharacterStatisticType.Farming, Level = src.FarmingLevel, Experience = src.FarmingExp },
                    new() { Type = CharacterStatisticType.Runecrafting, Level = src.RunecraftingLevel, Experience = src.RunecraftingExp },
                    new() { Type = CharacterStatisticType.Construction, Level = src.ConstructionLevel, Experience = src.ConstructionExp },
                    new() { Type = CharacterStatisticType.Hunter, Level = src.HunterLevel, Experience = src.HunterExp },
                    new() { Type = CharacterStatisticType.Summoning, Level = src.SummoningLevel, Experience = src.SummoningExp },
                    new() { Type = CharacterStatisticType.Dungeoneering, Level = src.DungeoneeringLevel, Experience = src.DungeoneeringExp }
                }
            };

        public static AppearanceDto? ToDto(Appearance? src) => src == null
            ? null
            : new AppearanceDto(
                src.Gender, src.HairColor, src.TorsoColor, src.LegColor, src.FeetColor, src.SkinColor,
                src.HairLook, src.BeardLook, src.TorsoLook, src.ArmsLook, src.WristLook, src.LegsLook,
                src.FeetLook, src.DisplayTitle);

        public static DetailsDto? ToDto(Details? src) => src == null
            ? null
            : new DetailsDto(src.CoordX, src.CoordY, src.CoordZ);

        public static StatisticsDto? ToDto(Statistics? src) => src == null
            ? null
            : new StatisticsDto(
                src.AttackLevel, src.AttackExp, src.DefenceLevel, src.DefenceExp, src.StrengthLevel, src.StrengthExp,
                src.ConstitutionLevel, src.ConstitutionExp, src.RangeLevel, src.RangeExp, src.PrayerLevel, src.PrayerExp,
                src.MagicLevel, src.MagicExp, src.CookingLevel, src.CookingExp, src.WoodcuttingLevel, src.WoodcuttingExp,
                src.FletchingLevel, src.FletchingExp, src.FishingLevel, src.FishingExp, src.FiremakingLevel, src.FiremakingExp,
                src.CraftingLevel, src.CraftingExp, src.SmithingLevel, src.SmithingExp, src.MiningLevel, src.MiningExp,
                src.HerbloreLevel, src.HerbloreExp, src.AgilityLevel, src.AgilityExp, src.ThievingLevel, src.ThievingExp,
                src.SlayerLevel, src.SlayerExp, src.FarmingLevel, src.FarmingExp, src.RunecraftingLevel, src.RunecraftingExp,
                src.ConstructionLevel, src.ConstructionExp, src.HunterLevel, src.HunterExp, src.SummoningLevel, src.SummoningExp,
                src.DungeoneeringLevel, src.DungeoneeringExp, src.LifePoints, src.PrayerPoints, src.RunEnergy,
                src.SpecialEnergy, src.PoisonAmount, src.PlayTime, src.XpCounters, src.TrackedXpCounters,
                src.EnabledXpCounters, src.TargetSkillLevels, src.TargetSkillExperiences);

        public static ItemCollectionDto? ToItemCollectionDto(IReadOnlyList<Item>? items)
        {
            if (items == null)
            {
                return null;
            }

            var bank = new List<ItemDto>();
            var inventory = new List<ItemDto>();
            var familiarInventory = new List<ItemDto>();
            var equipment = new List<ItemDto>();
            var rewards = new List<ItemDto>();
            var moneyPouch = new List<ItemDto>();

            foreach (var item in items)
            {
                var dto = new ItemDto(item.ItemId, item.Count, item.SlotId, item.ExtraData);
                switch (item.ContainerType)
                {
                    case ItemContainerType.Bank:
                        bank.Add(dto);
                        break;
                    case ItemContainerType.Inventory:
                        inventory.Add(dto);
                        break;
                    case ItemContainerType.FamiliarInventory:
                        familiarInventory.Add(dto);
                        break;
                    case ItemContainerType.Equipment:
                        equipment.Add(dto);
                        break;
                    case ItemContainerType.Reward:
                        rewards.Add(dto);
                        break;
                    case ItemContainerType.MoneyPouch:
                        moneyPouch.Add(dto);
                        break;
                }
            }

            return new ItemCollectionDto
            {
                Bank = bank,
                Inventory = inventory,
                FamiliarInventory = familiarInventory,
                Equipment = equipment,
                Rewards = rewards,
                MoneyPouch = moneyPouch
            };
        }

        public static FamiliarDto? ToDto(Familiar? src) => src == null
            ? null
            : new FamiliarDto(src.FamiliarId, src.SpecialMovePoints, src.IsUsingSpecialMove, src.TicksRemaining);

        public static MusicDto? ToDto(Music? src) => src == null
            ? null
            : new MusicDto(src.UnlockedMusicIds, src.PlaylistMusicIds, src.IsPlaylistToggled, src.IsShuffleToggled);

        public static FarmingDto? ToDto(Farming? src) => src == null
            ? null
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
                        Condition = p.Condition
                    })
                    .ToList()
            };

        public static SlayerDto? ToDto(Slayer? src) => src == null
            ? null
            : new SlayerDto
            {
                Task = src.Task == null
                    ? null
                    : new SlayerDto.SlayerTaskDto { Id = src.Task.Id, KillCount = src.Task.KillCount }
            };

        public static NotesDto? ToDto(Notes? src) => src == null
            ? null
            : new NotesDto
            {
                Notes = src.AllNotes
                    .Select(n => new NotesDto.NoteDto { Id = n.Id, Color = n.Color, Text = n.Text })
                    .ToList()
            };

        public static ProfileDto? ToDto(ProfileModel? src) => src == null
            ? null
            : new ProfileDto { JsonData = src.JsonData };

        public static ItemAppearanceCollectionDto? ToItemAppearanceCollectionDto(IReadOnlyList<ItemAppearance>? appearances) => appearances == null
            ? null
            : new ItemAppearanceCollectionDto
            {
                Appearances = appearances
                    .Select(a => new ItemAppearanceDto
                    {
                        Id = a.Id,
                        MaleModels = a.MaleModels,
                        FemaleModels = a.FemaleModels,
                        ModelColors = a.ModelColors,
                        TextureColors = a.TextureColors
                    })
                    .ToList()
            };

        public static StateDto? ToDto(State? src) => src == null
            ? null
            : new StateDto
            {
                StatesEx = src.StatesEx
                    .Select(s => new StateDto.StateExDto { Id = s.Id, TicksLeft = s.TicksLeft })
                    .ToList()
            };

        public static Farming.Patch ToFarmingPatch(CharactersFarmingPatch src) =>
            new()
            {
                Id = Convert.ToInt32(src.PatchId),
                SeedId = Convert.ToInt32(src.SeedId),
                Condition = Convert.ToInt32(src.ConditionFlag),
                CurrentCycle = Convert.ToInt32(src.CurrentCycle),
                CurrentCycleTicks = Convert.ToInt32(src.CurrentCycleTicks),
                ProductCount = Convert.ToInt32(src.ProductCount)
            };

        public static ItemAppearance ToItemAppearance(CharactersItemsLook src) =>
            new()
            {
                Id = src.ItemId,
                MaleModels = [src.MaleWornModel1, src.MaleWornModel2, src.MaleWornModel3],
                FemaleModels = [src.FemaleWornModel1, src.FemaleWornModel2, src.FemaleWornModel3],
                TextureColors = StringUtilities.SelectIntFromString(src.TextureColours!).ToArray(),
                ModelColors = StringUtilities.SelectIntFromString(src.ModelColours!).ToArray()
            };

        public static Music ToMusic(CharactersMusic music, CharactersMusicPlaylist playlist) =>
            new()
            {
                UnlockedMusicIds = StringUtilities.SelectIntFromString(music.UnlockedMusic).ToArray(),
                PlaylistMusicIds = StringUtilities.SelectIntFromString(playlist.Playlist).ToArray(),
                IsShuffleToggled = playlist.ShuffleToggled == 1,
                IsPlaylistToggled = playlist.PlaylistToggled == 1
            };

        public static void ApplyAppearance(AppearanceDto src, CharactersLook dest)
        {
            dest.Gender = checked((short)src.Gender);
            dest.HairColor = checked((short)src.HairColor);
            dest.TorsoColor = checked((short)src.TorsoColor);
            dest.LegColor = checked((short)src.LegColor);
            dest.FeetColor = checked((short)src.FeetColor);
            dest.SkinColor = checked((short)src.SkinColor);
            dest.HairLook = src.HairLook;
            dest.BeardLook = src.BeardLook;
            dest.TorsoLook = src.TorsoLook;
            dest.ArmsLook = src.ArmsLook;
            dest.WristLook = src.WristLook;
            dest.LegsLook = src.LegsLook;
            dest.FeetLook = src.FeetLook;
            dest.DisplayTitle = checked((byte)src.DisplayTitle);
        }

        public static void ApplyStatistics(StatisticsDto src, CharactersStatistic dest)
        {
            dest.AttackLevel = checked((byte)src.AttackLevel);
            dest.AttackExp = src.AttackExp;
            dest.DefenceLevel = checked((byte)src.DefenceLevel);
            dest.DefenceExp = src.DefenceExp;
            dest.StrengthLevel = checked((byte)src.StrengthLevel);
            dest.StrengthExp = src.StrengthExp;
            dest.ConstitutionLevel = checked((byte)src.ConstitutionLevel);
            dest.ConstitutionExp = src.ConstitutionExp;
            dest.RangeLevel = checked((byte)src.RangeLevel);
            dest.RangeExp = src.RangeExp;
            dest.PrayerLevel = checked((byte)src.PrayerLevel);
            dest.PrayerExp = src.PrayerExp;
            dest.MagicLevel = checked((byte)src.MagicLevel);
            dest.MagicExp = src.MagicExp;
            dest.CookingLevel = checked((byte)src.CookingLevel);
            dest.CookingExp = src.CookingExp;
            dest.WoodcuttingLevel = checked((byte)src.WoodcuttingLevel);
            dest.WoodcuttingExp = src.WoodcuttingExp;
            dest.FletchingLevel = checked((byte)src.FletchingLevel);
            dest.FletchingExp = src.FletchingExp;
            dest.FishingLevel = checked((byte)src.FishingLevel);
            dest.FishingExp = src.FishingExp;
            dest.FiremakingLevel = checked((byte)src.FiremakingLevel);
            dest.FiremakingExp = src.FiremakingExp;
            dest.CraftingLevel = checked((byte)src.CraftingLevel);
            dest.CraftingExp = src.CraftingExp;
            dest.SmithingLevel = checked((byte)src.SmithingLevel);
            dest.SmithingExp = src.SmithingExp;
            dest.MiningLevel = checked((byte)src.MiningLevel);
            dest.MiningExp = src.MiningExp;
            dest.HerbloreLevel = checked((byte)src.HerbloreLevel);
            dest.HerbloreExp = src.HerbloreExp;
            dest.AgilityLevel = checked((byte)src.AgilityLevel);
            dest.AgilityExp = src.AgilityExp;
            dest.ThievingLevel = checked((byte)src.ThievingLevel);
            dest.ThievingExp = src.ThievingExp;
            dest.SlayerLevel = checked((byte)src.SlayerLevel);
            dest.SlayerExp = src.SlayerExp;
            dest.FarmingLevel = checked((byte)src.FarmingLevel);
            dest.FarmingExp = src.FarmingExp;
            dest.RunecraftingLevel = checked((byte)src.RunecraftingLevel);
            dest.RunecraftingExp = src.RunecraftingExp;
            dest.ConstructionLevel = checked((byte)src.ConstructionLevel);
            dest.ConstructionExp = src.ConstructionExp;
            dest.HunterLevel = checked((byte)src.HunterLevel);
            dest.HunterExp = src.HunterExp;
            dest.SummoningLevel = checked((byte)src.SummoningLevel);
            dest.SummoningExp = src.SummoningExp;
            dest.DungeoneeringLevel = checked((byte)src.DungeoneeringLevel);
            dest.DungeoneeringExp = src.DungeoneeringExp;
            dest.LifePoints = checked((ushort)src.LifePoints);
            dest.PrayerPoints = checked((ushort)src.PrayerPoints);
            dest.RunEnergy = checked((byte)src.RunEnergy);
            dest.SpecialEnergy = checked((ushort)src.SpecialEnergy);
            dest.PoisonAmount = checked((ushort)src.PoisonAmount);
            dest.PlayTime = checked((ulong)src.PlayTime);
            dest.XpCounters = string.Join(',', src.XpCounters);
            dest.TrackedXpCounters = string.Join(',', src.TrackedXpCounters);
            dest.EnabledXpCounters = string.Join(',', src.EnabledXpCounters.Select(value => value ? 1 : 0));
            dest.TargetSkillLevels = string.Join(',', src.TargetSkillLevels);
            dest.TargetSkillExperiences = string.Join(',', src.TargetSkillExperiences.Select(value => value.ToString(CultureInfo.InvariantCulture)));
        }

        public static void ApplyFamiliar(FamiliarDto src, CharactersFamiliar dest)
        {
            dest.FamiliarId = checked((ushort)src.FamiliarId);
            dest.SpecialMovePoints = checked((ushort)src.SpecialMovePoints);
            dest.UsingSpecialMove = src.IsUsingSpecialMove ? (byte)1 : (byte)0;
            dest.TicksRemaining = checked((uint)src.TicksRemaining);
        }

        public static void ApplyMusic(MusicDto src, CharactersMusic dest) =>
            dest.UnlockedMusic = string.Join(',', src.UnlockedMusicIds);

        public static void ApplyMusicPlaylist(MusicDto src, CharactersMusicPlaylist dest)
        {
            dest.Playlist = string.Join(',', src.PlaylistMusicIds);
            dest.PlaylistToggled = src.IsPlaylistToggled ? (byte)1 : (byte)0;
            dest.ShuffleToggled = src.IsShuffleToggled ? (byte)1 : (byte)0;
        }

        public static void ApplyFarmingPatch(FarmingDto.PatchDto src, CharactersFarmingPatch dest)
        {
            dest.PatchId = checked((uint)src.Id);
            dest.SeedId = checked((ushort)src.SeedId);
            dest.ConditionFlag = checked((uint)src.Condition);
            dest.CurrentCycle = checked((byte)src.CurrentCycle);
            dest.CurrentCycleTicks = checked((uint)src.CurrentCycleTicks);
            dest.ProductCount = checked((uint)src.ProductCount);
        }

        public static CharactersItem ToCharactersItem(ItemDto src, uint masterId, ItemContainerType containerType) =>
            new()
            {
                MasterId = masterId,
                ItemId = checked((ushort)src.ItemId),
                Count = src.Count,
                SlotId = checked((ushort)src.SlotId),
                ContainerType = (sbyte)containerType,
                ExtraData = src.ExtraData
            };

        public static void ApplyItemAppearance(ItemAppearanceDto src, CharactersItemsLook dest)
        {
            dest.ItemId = checked((ushort)src.Id);
            dest.MaleWornModel1 = src.MaleModels[0];
            dest.MaleWornModel2 = src.MaleModels[1];
            dest.MaleWornModel3 = src.MaleModels[2];
            dest.FemaleWornModel1 = src.FemaleModels[0];
            dest.FemaleWornModel2 = src.FemaleModels[1];
            dest.FemaleWornModel3 = src.FemaleModels[2];
            dest.ModelColours = string.Join(',', src.ModelColors);
            dest.TextureColours = string.Join(',', src.TextureColors);
        }

        public static void ApplyNote(NotesDto.NoteDto src, CharactersNote dest)
        {
            dest.NoteId = checked((byte)src.Id);
            dest.Colour = checked((byte)src.Color);
            dest.Text = src.Text;
        }

        public static void ApplyProfile(ProfileDto src, CharactersProfile dest) =>
            dest.Data = src.JsonData;

        public static void ApplySlayerTask(SlayerDto.SlayerTaskDto src, CharactersSlayerTask dest)
        {
            dest.SlayerTaskId = checked((ushort)src.Id);
            dest.KillCount = checked((uint)src.KillCount);
        }

        public static void ApplyState(StateDto.StateExDto src, CharactersState dest)
        {
            dest.StateId = src.Id;
            dest.TicksLeft = src.TicksLeft;
        }
    }
}
