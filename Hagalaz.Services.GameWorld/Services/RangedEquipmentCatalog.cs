using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

/// <summary>
/// Preloads and validates ranged weapon compatibility profiles and ammunition definitions into immutable memory.
/// </summary>
public sealed class RangedEquipmentCatalog : IRangedEquipmentCatalog, IStartupService
{
    internal sealed class ReadModel(
        FrozenDictionary<int, RangedWeaponCompatibilityDto> weaponsByItemId,
        FrozenDictionary<int, RangedAmmoDefinitionDto> ammoByItemId,
        ImmutableArray<RangedAmmoDefinitionDto> arrows,
        ImmutableArray<RangedAmmoDefinitionDto> bolts)
    {
        public static readonly ReadModel Empty = new(
            FrozenDictionary<int, RangedWeaponCompatibilityDto>.Empty,
            FrozenDictionary<int, RangedAmmoDefinitionDto>.Empty,
            [],
            []);

        public FrozenDictionary<int, RangedWeaponCompatibilityDto> WeaponsByItemId { get; } = weaponsByItemId;
        public FrozenDictionary<int, RangedAmmoDefinitionDto> AmmoByItemId { get; } = ammoByItemId;
        public ImmutableArray<RangedAmmoDefinitionDto> Arrows { get; } = arrows;
        public ImmutableArray<RangedAmmoDefinitionDto> Bolts { get; } = bolts;
    }

    private readonly IServiceProvider _serviceProvider;
    private ReadModel _readModel = ReadModel.Empty;

    public RangedEquipmentCatalog(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

    public RangedWeaponCompatibilityDto? FindWeaponCompatibility(int itemId) =>
        _readModel.WeaponsByItemId.GetValueOrDefault(itemId);

    public RangedAmmoDefinitionDto? FindAmmoDefinition(int itemId) =>
        _readModel.AmmoByItemId.GetValueOrDefault(itemId);

    public IReadOnlyList<RangedAmmoDefinitionDto> FindAmmoByKind(RangedAmmoKind kind) => kind switch
    {
        RangedAmmoKind.Arrow => _readModel.Arrows,
        RangedAmmoKind.Bolt => _readModel.Bolts,
        _ => []
    };

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRangedEquipmentDefinitionRepository>();
        var profiles = await repository.FindAllCompatibilityProfiles()
            .Include(profile => profile.Weapons)
            .Include(profile => profile.Exceptions)
            .AsSplitQuery()
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var ammoDefinitions = await repository.FindAllAmmoDefinitions()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        _readModel = CreateReadModel(profiles, ammoDefinitions);
    }

    internal static ReadModel CreateReadModel(
        IEnumerable<CombatRangedCompatibilityProfile> profiles,
        IEnumerable<CombatRangedAmmoDefinition> ammoDefinitions)
    {
        var profileList = profiles as IReadOnlyCollection<CombatRangedCompatibilityProfile> ?? profiles.ToArray();
        var ammoList = ammoDefinitions as IReadOnlyCollection<CombatRangedAmmoDefinition> ?? ammoDefinitions.ToArray();

        if (profileList.Count == 0)
        {
            throw new InvalidOperationException("Ranged compatibility profiles cannot be empty.");
        }

        if (ammoList.Count == 0)
        {
            throw new InvalidOperationException("Ranged ammunition definitions cannot be empty.");
        }

        var ammoById = new Dictionary<int, RangedAmmoDefinitionDto>(ammoList.Count);
        var familyMetadata = new Dictionary<RangedAmmoFamily, (RangedAmmoKind Kind, byte? StandardTier)>();
        var arrowsBuilder = ImmutableArray.CreateBuilder<RangedAmmoDefinitionDto>();
        var boltsBuilder = ImmutableArray.CreateBuilder<RangedAmmoDefinitionDto>();

        foreach (var entity in ammoList)
        {
            var ammo = MapAndValidateAmmo(entity, ammoById, familyMetadata);
            ammoById.Add(ammo.ItemId, ammo);
            if (ammo.Kind == RangedAmmoKind.Arrow)
            {
                arrowsBuilder.Add(ammo);
            }
            else
            {
                boltsBuilder.Add(ammo);
            }
        }

        var seenProfileIds = new HashSet<int>(profileList.Count);
        var seenProfileNames = new HashSet<string>(profileList.Count, StringComparer.OrdinalIgnoreCase);
        var weaponsById = new Dictionary<int, RangedWeaponCompatibilityDto>();

        foreach (var profileEntity in profileList)
        {
            var profile = MapAndValidateProfile(profileEntity, seenProfileIds, seenProfileNames, familyMetadata);
            foreach (var weapon in profileEntity.Weapons)
            {
                if (weapon.WeaponItemId == 0)
                {
                    throw new InvalidOperationException($"Ranged compatibility profile '{profile.ProfileName}' contains weapon item ID 0.");
                }

                if (!weaponsById.TryAdd(weapon.WeaponItemId, profile))
                {
                    throw new InvalidOperationException(
                        $"Duplicate ranged weapon mapping for item ID {weapon.WeaponItemId} in profile '{profile.ProfileName}'.");
                }
            }
        }

        return new ReadModel(
            weaponsById.ToFrozenDictionary(),
            ammoById.ToFrozenDictionary(),
            arrowsBuilder.ToImmutable(),
            boltsBuilder.ToImmutable());
    }

    private static RangedAmmoDefinitionDto MapAndValidateAmmo(
        CombatRangedAmmoDefinition entity,
        Dictionary<int, RangedAmmoDefinitionDto> existingAmmo,
        Dictionary<RangedAmmoFamily, (RangedAmmoKind Kind, byte? StandardTier)> familyMetadata)
    {
        if (entity.ItemId == 0)
        {
            throw new InvalidOperationException("Ranged ammunition definition cannot use item ID 0.");
        }

        if (existingAmmo.ContainsKey(entity.ItemId))
        {
            throw new InvalidOperationException($"Duplicate ranged ammunition definition for item ID {entity.ItemId}.");
        }

        var kind = (RangedAmmoKind)entity.AmmoKind;
        if (kind is not (RangedAmmoKind.Arrow or RangedAmmoKind.Bolt))
        {
            throw new InvalidOperationException($"Invalid ranged ammunition kind '{entity.AmmoKind}' for item ID {entity.ItemId}.");
        }

        var family = (RangedAmmoFamily)entity.Family;
        if (family == RangedAmmoFamily.None || !Enum.IsDefined(family))
        {
            throw new InvalidOperationException($"Invalid ranged ammunition family '{entity.Family}' for item ID {entity.ItemId}.");
        }

        if (IsSelfAmmoFamily(family))
        {
            throw new InvalidOperationException(
                $"Self-ammunition family '{family}' cannot be registered as a quiver ammunition item (item ID {entity.ItemId}).");
        }

        if (GetFamilyKind(family) != kind)
        {
            throw new InvalidOperationException(
                $"Ranged ammunition family '{family}' does not match kind '{kind}' for item ID {entity.ItemId}.");
        }

        if (entity.StandardTier == 0)
        {
            throw new InvalidOperationException($"Ranged ammunition item ID {entity.ItemId} cannot have standard tier 0.");
        }

        if (entity.ActivationChance is < 0.0m or > 1.0m)
        {
            throw new InvalidOperationException(
                $"Ranged ammunition item ID {entity.ItemId} has out-of-range activation chance {entity.ActivationChance}.");
        }

        if (familyMetadata.TryGetValue(family, out var existingMeta))
        {
            if (existingMeta.Kind != kind || existingMeta.StandardTier != entity.StandardTier)
            {
                throw new InvalidOperationException(
                    $"Conflicting kind or standard tier for ranged ammunition family '{family}' at item ID {entity.ItemId}.");
            }
        }
        else
        {
            familyMetadata.Add(family, (kind, entity.StandardTier));
        }

        return new RangedAmmoDefinitionDto
        {
            ItemId = entity.ItemId,
            Kind = kind,
            Family = family,
            StandardTier = entity.StandardTier,
            ActivationChance = entity.ActivationChance.HasValue ? (double)entity.ActivationChance.Value : null
        };
    }

    private static RangedWeaponCompatibilityDto MapAndValidateProfile(
        CombatRangedCompatibilityProfile entity,
        HashSet<int> seenProfileIds,
        HashSet<string> seenProfileNames,
        Dictionary<RangedAmmoFamily, (RangedAmmoKind Kind, byte? StandardTier)> loadedFamilies)
    {
        if (entity.ProfileId <= 0)
        {
            throw new InvalidOperationException($"Invalid ranged compatibility profile ID {entity.ProfileId}.");
        }

        if (!seenProfileIds.Add(entity.ProfileId))
        {
            throw new InvalidOperationException($"Duplicate ranged compatibility profile ID {entity.ProfileId}.");
        }

        if (string.IsNullOrWhiteSpace(entity.Name))
        {
            throw new InvalidOperationException($"Ranged compatibility profile ID {entity.ProfileId} has an empty name.");
        }

        if (!seenProfileNames.Add(entity.Name))
        {
            throw new InvalidOperationException($"Duplicate ranged compatibility profile name '{entity.Name}'.");
        }

        var weaponKind = (RangedWeaponKind)entity.WeaponKind;
        if (weaponKind is not (RangedWeaponKind.Bow or RangedWeaponKind.Crossbow))
        {
            throw new InvalidOperationException(
                $"Invalid weapon kind '{entity.WeaponKind}' in ranged compatibility profile '{entity.Name}'.");
        }

        if (entity.MaxStandardTier == 0)
        {
            throw new InvalidOperationException(
                $"Ranged compatibility profile '{entity.Name}' cannot have max standard tier 0.");
        }

        RangedAmmoFamily? selfAmmoFamily = null;
        if (entity.SelfAmmoFamily.HasValue)
        {
            var candidate = (RangedAmmoFamily)entity.SelfAmmoFamily.Value;
            if (!Enum.IsDefined(candidate) || !IsSelfAmmoFamily(candidate))
            {
                throw new InvalidOperationException(
                    $"Invalid self-ammunition family '{entity.SelfAmmoFamily.Value}' in profile '{entity.Name}'.");
            }

            if (weaponKind != RangedWeaponKind.Bow)
            {
                throw new InvalidOperationException(
                    $"Self-ammunition family '{candidate}' is only valid for bows (profile '{entity.Name}').");
            }

            if (entity.MaxStandardTier.HasValue || entity.Exceptions.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Self-ammunition profile '{entity.Name}' cannot define max standard tier or exception families.");
            }

            selfAmmoFamily = candidate;
        }

        var expectedAmmoKind = weaponKind == RangedWeaponKind.Bow ? RangedAmmoKind.Arrow : RangedAmmoKind.Bolt;
        var exceptions = new HashSet<RangedAmmoFamily>(entity.Exceptions.Count);
        foreach (var exception in entity.Exceptions)
        {
            var family = (RangedAmmoFamily)exception.AmmoFamily;
            if (family == RangedAmmoFamily.None || !Enum.IsDefined(family) || IsSelfAmmoFamily(family))
            {
                throw new InvalidOperationException(
                    $"Invalid exception ammunition family '{exception.AmmoFamily}' in profile '{entity.Name}'.");
            }

            if (!exceptions.Add(family))
            {
                throw new InvalidOperationException(
                    $"Duplicate exception ammunition family '{family}' in profile '{entity.Name}'.");
            }

            if (GetFamilyKind(family) != expectedAmmoKind)
            {
                throw new InvalidOperationException(
                    $"Exception ammunition family '{family}' does not match weapon kind '{weaponKind}' in profile '{entity.Name}'.");
            }

            if (!loadedFamilies.ContainsKey(family))
            {
                throw new InvalidOperationException(
                    $"Exception ammunition family '{family}' in profile '{entity.Name}' has no loaded ammunition definition.");
            }
        }

        return new RangedWeaponCompatibilityDto(
            entity.ProfileId,
            entity.Name,
            weaponKind,
            entity.MaxStandardTier,
            selfAmmoFamily,
            exceptions.ToFrozenSet());
    }

    private static bool IsSelfAmmoFamily(RangedAmmoFamily family) =>
        family is RangedAmmoFamily.CrystalBowInfinite or RangedAmmoFamily.ZaryteBowInfinite;

    private static RangedAmmoKind GetFamilyKind(RangedAmmoFamily family) =>
        (ushort)family < 100 ? RangedAmmoKind.Arrow : RangedAmmoKind.Bolt;
}
