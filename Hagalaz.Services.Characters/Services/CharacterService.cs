using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Hagalaz.Exceptions;
using Hagalaz.FluentResults;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Services.Characters.Data;
using Hagalaz.Services.Characters.Services.Model;
using Hagalaz.Utilities;

namespace Hagalaz.Services.Characters.Services
{
    public class CharacterService : ICharacterService
    {
        private readonly ICharacterUnitOfWork _characterUnitOfWork;

        public CharacterService(ICharacterUnitOfWork characterUnitOfWork)
        {
            _characterUnitOfWork = characterUnitOfWork;
        }

        public async Task<Result<bool>> GetExistsAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var exists = await _characterUnitOfWork.CharacterRepository.FindById(masterId).AsNoTracking().Select(c => c.Id).AnyAsync(cancellationToken);
            if (!exists)
            {
                return ResultHelper.Fail(new NotFoundException("character"));
            }
            return exists;
        }

        public async Task<Result<long>> GetSnapshotRevisionAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var revision = await _characterUnitOfWork.CharacterRepository.FindById(masterId)
                .AsNoTracking()
                .Select(c => (long?)c.SnapshotRevision)
                .SingleOrDefaultAsync(cancellationToken);
            if (revision == null)
            {
                return ResultHelper.Fail(new NotFoundException("character"));
            }

            return revision.Value;
        }

        public async Task<Result<Appearance>> GetAppearanceAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var appearance = await _characterUnitOfWork.CharacterLookRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new Appearance
                {
                    Gender = src.Gender,
                    HairColor = src.HairColor,
                    TorsoColor = src.TorsoColor,
                    LegColor = src.LegColor,
                    FeetColor = src.FeetColor,
                    SkinColor = src.SkinColor,
                    HairLook = src.HairLook,
                    BeardLook = src.BeardLook,
                    TorsoLook = src.TorsoLook,
                    ArmsLook = src.ArmsLook,
                    WristLook = src.WristLook,
                    LegsLook = src.LegsLook,
                    FeetLook = src.FeetLook,
                    DisplayTitle = src.DisplayTitle
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (appearance == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(appearance)));
            }
            return appearance;
        }

        public async Task<Result<IReadOnlyList<ItemAppearance>>> GetItemAppearancesAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var rawItems = await _characterUnitOfWork.CharacterItemLookRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new
                {
                    src.ItemId,
                    src.MaleWornModel1,
                    src.MaleWornModel2,
                    src.MaleWornModel3,
                    src.FemaleWornModel1,
                    src.FemaleWornModel2,
                    src.FemaleWornModel3,
                    src.ModelColours,
                    src.TextureColours
                })
                .ToListAsync(cancellationToken);
            var items = rawItems
                .Select(src => new ItemAppearance
                {
                    Id = src.ItemId,
                    MaleModels = [src.MaleWornModel1, src.MaleWornModel2, src.MaleWornModel3],
                    FemaleModels = [src.FemaleWornModel1, src.FemaleWornModel2, src.FemaleWornModel3],
                    TextureColors = StringUtilities.SelectIntFromString(src.TextureColours!).ToArray(),
                    ModelColors = StringUtilities.SelectIntFromString(src.ModelColours!).ToArray()
                })
                .ToList();
            return items;
        }

        public async Task<Result<Details>> GetDetailsAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var details = await _characterUnitOfWork.CharacterRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new Details
                {
                    CoordX = src.CoordX,
                    CoordY = src.CoordY,
                    CoordZ = src.CoordZ
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (details == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(details)));
            }
            return details;
        }

        public async Task<Result<Familiar>> GetFamiliarAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var raw = await _characterUnitOfWork.CharacterFamiliarRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new
                {
                    src.FamiliarId,
                    src.SpecialMovePoints,
                    src.UsingSpecialMove,
                    src.TicksRemaining
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (raw == null)
            {
                return ResultHelper.Fail(new NotFoundException("familiar"));
            }
            return new Familiar
            {
                FamiliarId = raw.FamiliarId,
                SpecialMovePoints = raw.SpecialMovePoints,
                IsUsingSpecialMove = raw.UsingSpecialMove == 1,
                TicksRemaining = Convert.ToInt32(raw.TicksRemaining)
            };
        }

        public async Task<Result<Farming>> GetFarmingAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var rawPatches = await _characterUnitOfWork.CharacterFarmingRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new
                {
                    src.PatchId,
                    src.SeedId,
                    src.ConditionFlag,
                    src.CurrentCycle,
                    src.CurrentCycleTicks,
                    src.ProductCount
                })
                .ToListAsync(cancellationToken);
            var patches = rawPatches
                .Select(src => new Farming.Patch
                {
                    Id = Convert.ToInt32(src.PatchId),
                    Condition = Convert.ToInt32(src.ConditionFlag),
                    SeedId = src.SeedId,
                    CurrentCycleTicks = Convert.ToInt32(src.CurrentCycleTicks),
                    CurrentCycle = src.CurrentCycle,
                    ProductCount = Convert.ToInt32(src.ProductCount)
                })
                .ToList();
            return new Farming
            {
                Patches = patches
            };
        }

        public async Task<Result<IReadOnlyList<Item>>> GetItemsAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var items = await _characterUnitOfWork.CharacterItemRepository.FindByMasterId(masterId)
                .AsNoTracking()
                .Select(src => new Item
                {
                    ItemId = src.ItemId,
                    Count = src.Count,
                    SlotId = src.SlotId,
                    ContainerType = (ItemContainerType)src.ContainerType,
                    ExtraData = src.ExtraData
                })
                .ToListAsync(cancellationToken);
            return items;
        }

        public async Task<Result<Music>> GetMusicAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var music = await _characterUnitOfWork.CharacterMusicRepository.FindById(masterId).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            if (music == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(music)));
            }
            var playlist = await _characterUnitOfWork.CharacterMusicPlaylistRepository.FindById(masterId).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            if (playlist == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(playlist)));
            }
            return CharacterMappings.ToMusic(music, playlist);
        }

        public async Task<Result<Notes>> GetNotesAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var notes = await _characterUnitOfWork.CharacterNotesRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new Notes.Note
                {
                    Id = src.NoteId,
                    Color = src.Colour,
                    Text = src.Text
                })
                .ToListAsync(cancellationToken);
            return new Notes
            {
                AllNotes = notes
            };
        }

        public async Task<Result<TValue>> GetProfileDataByKeyAsync<TValue>(uint masterId, string key, CancellationToken cancellationToken = default)
        {
            var data = await _characterUnitOfWork.CharacterProfileRepository.FindProfileDataByKey(masterId, key).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
            if (data == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(data)));
            }
            try
            {
                var tData = JsonSerializer.Deserialize<TValue>(data);
                if (tData == null)
                {
                    return ResultHelper.Fail(new NotFoundException(nameof(tData)));
                }
                return tData;
            } 
            catch (Exception ex)
            {
                return ResultHelper.Fail(ex);
            }
        }

        public async Task<Result<ProfileModel>> GetProfileAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var profile = await _characterUnitOfWork.CharacterProfileRepository.FindProfileById(masterId)
                .AsNoTracking()
                .Select(src => new ProfileModel { JsonData = src.Data })
                .FirstOrDefaultAsync(cancellationToken);
            if (profile == null)
            {
                return ResultHelper.Fail(new NotFoundException(nameof(profile)));
            }
            return profile;
        }

        public async Task<Result<Slayer>> GetSlayerAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var raw = await _characterUnitOfWork.CharacterSlayerRepository.FindById(masterId)
                .AsNoTracking()
                .Select(src => new { src.SlayerTaskId, src.KillCount })
                .FirstOrDefaultAsync(cancellationToken);
            if (raw == null)
            {
                return ResultHelper.Fail(new NotFoundException("task"));
            }
            return new Slayer
            {
                Task = new Slayer.SlayerTask
                {
                    Id = raw.SlayerTaskId,
                    KillCount = Convert.ToInt32(raw.KillCount)
                }
            };
        }

        public async Task<Result<Statistics>> GetStatisticsAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var src = await _characterUnitOfWork.CharacterStatisticsRepository.FindById(masterId)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
            if (src == null)
            {
                return ResultHelper.Fail(new NotFoundException("statistics"));
            }
            return new Statistics
            {
                AttackLevel = src.AttackLevel,
                AttackExp = src.AttackExp,
                DefenceLevel = src.DefenceLevel,
                DefenceExp = src.DefenceExp,
                StrengthLevel = src.StrengthLevel,
                StrengthExp = src.StrengthExp,
                ConstitutionLevel = src.ConstitutionLevel,
                ConstitutionExp = src.ConstitutionExp,
                RangeLevel = src.RangeLevel,
                RangeExp = src.RangeExp,
                PrayerLevel = src.PrayerLevel,
                PrayerExp = src.PrayerExp,
                MagicLevel = src.MagicLevel,
                MagicExp = src.MagicExp,
                CookingLevel = src.CookingLevel,
                CookingExp = src.CookingExp,
                WoodcuttingLevel = src.WoodcuttingLevel,
                WoodcuttingExp = src.WoodcuttingExp,
                FletchingLevel = src.FletchingLevel,
                FletchingExp = src.FletchingExp,
                FishingLevel = src.FishingLevel,
                FishingExp = src.FishingExp,
                FiremakingLevel = src.FiremakingLevel,
                FiremakingExp = src.FiremakingExp,
                CraftingLevel = src.CraftingLevel,
                CraftingExp = src.CraftingExp,
                SmithingLevel = src.SmithingLevel,
                SmithingExp = src.SmithingExp,
                MiningLevel = src.MiningLevel,
                MiningExp = src.MiningExp,
                HerbloreLevel = src.HerbloreLevel,
                HerbloreExp = src.HerbloreExp,
                AgilityLevel = src.AgilityLevel,
                AgilityExp = src.AgilityExp,
                ThievingLevel = src.ThievingLevel,
                ThievingExp = src.ThievingExp,
                SlayerLevel = src.SlayerLevel,
                SlayerExp = src.SlayerExp,
                FarmingLevel = src.FarmingLevel,
                FarmingExp = src.FarmingExp,
                RunecraftingLevel = src.RunecraftingLevel,
                RunecraftingExp = src.RunecraftingExp,
                ConstructionLevel = src.ConstructionLevel,
                ConstructionExp = src.ConstructionExp,
                HunterLevel = src.HunterLevel,
                HunterExp = src.HunterExp,
                SummoningLevel = src.SummoningLevel,
                SummoningExp = src.SummoningExp,
                DungeoneeringLevel = src.DungeoneeringLevel,
                DungeoneeringExp = src.DungeoneeringExp,
                LifePoints = src.LifePoints,
                PrayerPoints = src.PrayerPoints,
                RunEnergy = src.RunEnergy,
                SpecialEnergy = src.SpecialEnergy,
                PoisonAmount = src.PoisonAmount,
                PlayTime = Convert.ToInt64(src.PlayTime),
                XpCounters = StringUtilities.SelectIntFromString(src.XpCounters).ToArray(),
                TrackedXpCounters = StringUtilities.SelectIntFromString(src.TrackedXpCounters).ToArray(),
                EnabledXpCounters = StringUtilities.SelectBoolFromString(src.EnabledXpCounters).ToArray(),
                TargetSkillLevels = StringUtilities.SelectIntFromString(src.TargetSkillLevels).ToArray(),
                TargetSkillExperiences = StringUtilities.SelectDoubleFromString(src.TargetSkillExperiences).ToArray()
            };
        }

        public async Task<Result<State>> GetStateAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            var states = await _characterUnitOfWork.CharacterStateRepository.FindAll()
                .Where(c => c.MasterId == masterId)
                .AsNoTracking()
                .Select(src => new State.StateEx { Id = src.StateId, TicksLeft = src.TicksLeft })
                .ToListAsync(cancellationToken);
            return new State { StatesEx = states };
        }
    }
}
