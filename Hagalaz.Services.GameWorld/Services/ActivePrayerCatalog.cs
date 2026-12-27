using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

/// <summary>
/// Preloads and validates active standard prayer and Ancient Curse definitions into immutable slot-indexed memory.
/// </summary>
public sealed class ActivePrayerCatalog(IServiceProvider serviceProvider) : IActivePrayerCatalog, IStartupService
{
    internal sealed class ReadModel(
        ImmutableArray<ActivePrayerDefinitionDto> standardBySlot,
        ImmutableArray<ActivePrayerDefinitionDto> cursesBySlot)
    {
        public static readonly ReadModel Empty = new([], []);

        public ImmutableArray<ActivePrayerDefinitionDto> StandardBySlot { get; } = standardBySlot;
        public ImmutableArray<ActivePrayerDefinitionDto> CursesBySlot { get; } = cursesBySlot;
        public IReadOnlyList<ActivePrayerDefinitionDto> StandardPrayersView { get; } = standardBySlot;
        public IReadOnlyList<ActivePrayerDefinitionDto> AncientCursesView { get; } = cursesBySlot;
    }

    private ReadModel _readModel = ReadModel.Empty;

    public IReadOnlyList<ActivePrayerDefinitionDto> StandardPrayers => _readModel.StandardPrayersView;

    public IReadOnlyList<ActivePrayerDefinitionDto> AncientCurses => _readModel.AncientCursesView;

    public ActivePrayerDefinitionDto GetDefinition(NormalPrayer prayer) =>
        TryGetDefinition(prayer, out var definition)
            ? definition
            : throw new InvalidOperationException($"Active standard prayer definition '{prayer}' is not loaded.");

    public ActivePrayerDefinitionDto GetDefinition(AncientCurses curse) =>
        TryGetDefinition(curse, out var definition)
            ? definition
            : throw new InvalidOperationException($"Active Ancient Curse definition '{curse}' is not loaded.");

    public bool TryGetDefinition(NormalPrayer prayer, out ActivePrayerDefinitionDto definition) =>
        TryGetDefinition(prayer.SlotIndex, prayer, _readModel.StandardBySlot, NormalPrayer.All, out definition);

    public bool TryGetDefinition(AncientCurses curse, out ActivePrayerDefinitionDto definition) =>
        TryGetDefinition(curse.SlotIndex, curse, _readModel.CursesBySlot, Game.Abstractions.Model.Creatures.Characters.AncientCurses.All, out definition);

    public bool TryGetStandardPrayer(int slotIndex, out NormalPrayer prayer) =>
        TryGetBySlot(slotIndex, _readModel.StandardBySlot, NormalPrayer.All, out prayer);

    public bool TryGetAncientCurse(int slotIndex, out AncientCurses curse) =>
        TryGetBySlot(slotIndex, _readModel.CursesBySlot, Game.Abstractions.Model.Creatures.Characters.AncientCurses.All, out curse);

    private static bool TryGetDefinition<TPrayer>(
        int slot,
        TPrayer expected,
        ImmutableArray<ActivePrayerDefinitionDto> entries,
        ImmutableArray<TPrayer> expectedMembers,
        out ActivePrayerDefinitionDto definition)
        where TPrayer : struct
    {
        if ((uint)slot < (uint)entries.Length && EqualityComparer<TPrayer>.Default.Equals(expectedMembers[slot], expected))
        {
            definition = entries[slot];
            return true;
        }

        definition = null!;
        return false;
    }

    private static bool TryGetBySlot<TPrayer>(
        int slotIndex,
        ImmutableArray<ActivePrayerDefinitionDto> entries,
        ImmutableArray<TPrayer> expectedMembers,
        out TPrayer value)
        where TPrayer : struct
    {
        if ((uint)slotIndex < (uint)entries.Length)
        {
            value = expectedMembers[slotIndex];
            return true;
        }

        value = default;
        return false;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IActivePrayerDefinitionRepository>();
        var entities = await repository.FindAllAsync(cancellationToken);
        _readModel = CreateReadModel(entities);
    }

    internal static ReadModel CreateReadModel(IEnumerable<SkillsActivePrayerDefinition> entities)
    {
        var list = entities as IReadOnlyCollection<SkillsActivePrayerDefinition> ?? entities.ToArray();
        if (list.Count == 0)
        {
            throw new InvalidOperationException("Active prayer definitions cannot be empty.");
        }

        var standardSlots = new ActivePrayerDefinitionDto?[NormalPrayer.All.Length];
        var curseSlots = new ActivePrayerDefinitionDto?[Game.Abstractions.Model.Creatures.Characters.AncientCurses.All.Length];
        var standardBits = new HashSet<byte>();
        var curseBits = new HashSet<byte>();

        foreach (var dto in list.Select(MapAndValidate))
        {
            var isStandard = dto.Book == PrayerBook.StandardBook;
            var targetSlots = isStandard ? standardSlots : curseSlots;
            var usedBits = isStandard ? standardBits : curseBits;

            if (targetSlots[dto.SlotIndex] is not null)
            {
                throw new InvalidOperationException(
                    $"Duplicate active prayer definition for book '{dto.Book}' slot {dto.SlotIndex} ('{dto.PrayerKey}').");
            }

            if (!usedBits.Add((byte)dto.ActivationBit))
            {
                throw new InvalidOperationException(
                    $"Duplicate activation bit {dto.ActivationBit} for active prayer book '{dto.Book}' ('{dto.PrayerKey}').");
            }

            targetSlots[dto.SlotIndex] = dto;
        }

        EnsureComplete(PrayerBook.StandardBook, standardSlots, NormalPrayer.All);
        EnsureComplete(PrayerBook.CursesBook, curseSlots, Game.Abstractions.Model.Creatures.Characters.AncientCurses.All);

        return new ReadModel(
            standardSlots.Select(slot => slot!).ToImmutableArray(),
            curseSlots.Select(slot => slot!).ToImmutableArray());
    }

    private static ActivePrayerDefinitionDto MapAndValidate(SkillsActivePrayerDefinition entity)
    {
        if (!PrayerBook.TryParse(entity.PrayerBook, out var book))
        {
            throw new InvalidOperationException($"Invalid active prayer book '{entity.PrayerBook}'.");
        }

        var isStandard = book == PrayerBook.StandardBook;
        var slotCount = isStandard ? NormalPrayer.All.Length : Game.Abstractions.Model.Creatures.Characters.AncientCurses.All.Length;
        if (entity.SlotIndex >= slotCount)
        {
            throw new InvalidOperationException(
                $"Out-of-range slot index {entity.SlotIndex} for active prayer book '{book}'.");
        }

        var expectedKey = isStandard
            ? NormalPrayer.All[entity.SlotIndex].Value
            : Game.Abstractions.Model.Creatures.Characters.AncientCurses.All[entity.SlotIndex].Value;
        if (!string.Equals(entity.PrayerKey, expectedKey, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Active prayer key '{entity.PrayerKey}' does not match expected key '{expectedKey}' for book '{book}' slot {entity.SlotIndex}.");
        }

        if (entity.RequiredLevel is < 1 or > 99)
        {
            throw new InvalidOperationException(
                $"Invalid required Prayer level {entity.RequiredLevel} for '{book}.{entity.PrayerKey}'.");
        }

        if (entity.BaseDrainIntervalMs <= 0)
        {
            throw new InvalidOperationException(
                $"Invalid base drain interval {entity.BaseDrainIntervalMs} ms for '{book}.{entity.PrayerKey}'.");
        }

        if (entity.ActivationBit > 30)
        {
            throw new InvalidOperationException(
                $"Out-of-range activation bit {entity.ActivationBit} for '{book}.{entity.PrayerKey}'.");
        }

        var deactivates = ValidateDeactivations(entity, book, slotCount);
        NormalPrayer? standardPrayer = isStandard ? NormalPrayer.All[entity.SlotIndex] : null;
        AncientCurses? ancientCurse = isStandard ? null : Game.Abstractions.Model.Creatures.Characters.AncientCurses.All[entity.SlotIndex];
        return new ActivePrayerDefinitionDto
        {
            Book = book,
            SlotIndex = entity.SlotIndex,
            PrayerKey = standardPrayer is { } std ? ActivePrayerKey.From(std) : ActivePrayerKey.From(ancientCurse!.Value),
            StandardPrayer = standardPrayer,
            AncientCurse = ancientCurse,
            RequiredLevel = entity.RequiredLevel,
            BaseDrainIntervalMs = entity.BaseDrainIntervalMs,
            ActivationBit = entity.ActivationBit,
            DeactivatesSlots = deactivates
        };
    }

    private static ImmutableArray<int> ValidateDeactivations(
        SkillsActivePrayerDefinition entity,
        PrayerBook book,
        int slotCount)
    {
        if (entity.Deactivations.Count == 0)
        {
            return [];
        }

        var seen = new HashSet<int>(entity.Deactivations.Count);
        var builder = ImmutableArray.CreateBuilder<int>(entity.Deactivations.Count);
        foreach (var target in entity.Deactivations.Select(static deactivation => deactivation.DeactivatesSlotIndex))
        {
            if (target >= slotCount)
            {
                throw new InvalidOperationException(
                    $"Out-of-range deactivation slot {target} for '{book}.{entity.PrayerKey}'.");
            }

            if (target == entity.SlotIndex)
            {
                throw new InvalidOperationException(
                    $"Self-deactivation slot {target} is invalid for '{book}.{entity.PrayerKey}'.");
            }

            if (!seen.Add(target))
            {
                throw new InvalidOperationException(
                    $"Duplicate deactivation slot {target} for '{book}.{entity.PrayerKey}'.");
            }

            builder.Add(target);
        }

        builder.Sort();
        return builder.MoveToImmutable();
    }

    private static void EnsureComplete<TPrayer>(
        PrayerBook book,
        ActivePrayerDefinitionDto?[] slots,
        ImmutableArray<TPrayer> expectedMembers)
        where TPrayer : struct
    {
        var missing = new List<string>();
        for (var i = 0; i < slots.Length; i++)
        {
            if (slots[i] is null)
            {
                missing.Add($"{book}.{expectedMembers[i]} (slot {i})");
            }
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Missing active prayer definitions: {string.Join(", ", missing)}.");
        }
    }
}
