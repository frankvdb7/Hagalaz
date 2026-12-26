using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Deterministically seeds ranged ammunition classifications, weapon compatibility profiles,
/// and base enchanted bolt / bolt-rack activation chances without overwriting existing rows.
/// </summary>
public sealed class RangedEquipmentDefinitionSeeder : IGameWorldSeeder
{
    private sealed record AmmoSpec(
        RangedAmmoKind Kind,
        RangedAmmoFamily Family,
        byte? StandardTier,
        ushort[] ItemIds);

    private sealed record ProfileSpec(
        int ProfileId,
        string Name,
        RangedWeaponKind WeaponKind,
        byte? MaxStandardTier,
        RangedAmmoFamily? SelfAmmoFamily,
        ushort[] WeaponItemIds,
        RangedAmmoFamily[] ExceptionFamilies);

    private static readonly Dictionary<ushort, decimal> _activationChances = new()
    {
        [9236] = 0.0900m, // Opal bolts (e)
        [9237] = 0.0000m, // Jade bolts (e) - currently disabled
        [9238] = 0.1000m, // Pearl bolts (e)
        [9239] = 0.1100m, // Topaz bolts (e)
        [9240] = 0.9000m, // Sapphire bolts (e)
        [9241] = 0.4000m, // Emerald bolts (e)
        [9242] = 0.1500m, // Ruby bolts (e)
        [9243] = 0.1200m, // Diamond bolts (e)
        [9244] = 0.1000m, // Dragon bolts (e)
        [9245] = 0.7000m, // Onyx bolts (e)
        [4740] = 0.2000m  // Bolt rack (Karil)
    };

    private static readonly AmmoSpec[] _ammoSpecs =
    [
        // Standard arrows
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BronzeArrow, 1, [882, 883, 5616, 5622]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.IronArrow, 2, [884, 885, 5617, 5623]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.SteelArrow, 3, [886, 887, 5618, 5624]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.MithrilArrow, 4, [888, 889, 5619, 5625]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.AdamantineArrow, 5, [890, 891, 5620, 5626]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.RuneArrow, 6, [892, 893, 5621, 5627]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.DragonArrow, 7, [11212, 11227, 11228, 11229]),

        // Brutal arrows
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalBronzeArrow, null, [4773]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalIronArrow, null, [4778]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalSteelArrow, null, [4783]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalBlackArrow, null, [4788]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalMithrilArrow, null, [4793]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalAdamantineArrow, null, [4798]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BrutalRuneArrow, null, [4803]),

        // Fire arrows
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireBronzeArrow, null, [598, 942]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireIronArrow, null, [2532, 2533]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireSteelArrow, null, [2534, 2535]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireMithrilArrow, null, [2536, 2537]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireAdamantineArrow, null, [2538, 2539]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireRuneArrow, null, [2540, 2541]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.FireDragonArrow, null, [11217]),

        // Special arrows
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.SaradominArrow, null, [19152]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.GuthixArrow, null, [19157]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.ZamorakArrow, null, [19162]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.IceArrow, null, [78]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.OgreArrow, null, [2865, 2866]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.TrainingArrow, null, [9706]),
        new(RangedAmmoKind.Arrow, RangedAmmoFamily.BroadArrow, null, [4160]),

        // Standard bolts
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BronzeBolt, 1, [877, 878, 6061, 6062, 879, 9236]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BarbedBolt, 1, [881]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BluriteBolt, 2, [9139, 9286, 9293, 9300, 9335, 9237]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.SilverBolt, 3, [9145, 9292, 9299, 9306]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.IronBolt, 3, [9140, 9287, 9294, 9301, 880, 9238]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.SteelBolt, 4, [9141, 9288, 9295, 9302, 9336, 9239]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BlackBolt, 5, [13083, 13084, 13085, 13086]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.MithrilBolt, 6, [9142, 9289, 9296, 9303, 9337, 9240, 9338, 9241]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.AdamantineBolt, 7, [9143, 9290, 9297, 9304, 9339, 9242, 9340, 9243]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.RuniteBolt, 8, [9144, 9291, 9298, 9305, 9341, 9244, 9342, 9245]),

        // Special bolts
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BoneBolt, null, [8882]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.MithrilGrapple, null, [9419]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BoltRack, null, [4740]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BroadTippedBolt, null, [13480]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.KebbitBolt, null, [10158]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.LongKebbitBolt, null, [10159]),

        // Bane bolts
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.AbyssalbaneBolt, null, [21675, 21701, 21702, 21703]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.BasiliskbaneBolt, null, [21670, 21687, 21688, 21689]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.DragonbaneBolt, null, [21660, 21680, 21681, 21682]),
        new(RangedAmmoKind.Bolt, RangedAmmoFamily.WallasalkibaneBolt, null, [21665, 21694, 21695, 21696])
    ];

    private static readonly ProfileSpec[] _profileSpecs =
    [
        new(1, "bow_training", RangedWeaponKind.Bow, null, null, [9705], [RangedAmmoFamily.TrainingArrow]),
        new(2, "bow_standard_iron", RangedWeaponKind.Bow, 2, null, [839, 841], []),
        new(3, "bow_standard_steel", RangedWeaponKind.Bow, 3, null, [843, 845], []),
        new(4, "bow_standard_mithril", RangedWeaponKind.Bow, 4, null, [847, 849], []),
        new(5, "bow_standard_adamantine", RangedWeaponKind.Bow, 5, null, [851, 13523, 853, 13524, 18331], []),
        new(6, "bow_standard_rune_ice", RangedWeaponKind.Bow, 6, null, [855, 13525, 857, 13526, 10282, 13542], [RangedAmmoFamily.IceArrow]),
        new(7, "bow_magic_and_god", RangedWeaponKind.Bow, 6, null,
            [859, 13527, 861, 13528, 10284, 13543, 18332, 19143, 19145, 19146, 19148, 19149, 19151],
            [RangedAmmoFamily.IceArrow, RangedAmmoFamily.SaradominArrow, RangedAmmoFamily.GuthixArrow, RangedAmmoFamily.ZamorakArrow]),
        new(8, "bow_dark", RangedWeaponKind.Bow, 7, null,
            [11235, 13405, 15701, 15702, 15703, 15704],
            [RangedAmmoFamily.SaradominArrow, RangedAmmoFamily.GuthixArrow, RangedAmmoFamily.ZamorakArrow]),
        new(9, "bow_ogre", RangedWeaponKind.Bow, 6, null,
            [2883, 4827],
            [
                RangedAmmoFamily.OgreArrow,
                RangedAmmoFamily.BrutalBronzeArrow,
                RangedAmmoFamily.BrutalIronArrow,
                RangedAmmoFamily.BrutalSteelArrow,
                RangedAmmoFamily.BrutalBlackArrow,
                RangedAmmoFamily.BrutalMithrilArrow,
                RangedAmmoFamily.BrutalAdamantineArrow,
                RangedAmmoFamily.BrutalRuneArrow
            ]),
        new(10, "bow_crystal_self_ammo", RangedWeaponKind.Bow, null, RangedAmmoFamily.CrystalBowInfinite,
            [4212, 4214, 4215, 4216, 4217, 4218, 4219, 4220, 4221, 4222, 4223], []),
        new(11, "bow_zaryte_self_ammo", RangedWeaponKind.Bow, null, RangedAmmoFamily.ZaryteBowInfinite,
            [20171, 20173], []),
        new(12, "bow_no_compatible_ammo", RangedWeaponKind.Bow, null, null,
            [
                10280, 13541, 14121,
                16317, 16319, 16321, 16323, 16325, 16327, 16329, 16331, 16333, 16335, 16337,
                16867, 16869, 16871, 16873, 16875, 16877, 16879, 16881, 16883, 16885, 16887,
                16975, 17295, 21332
            ], []),
        new(13, "crossbow_standard_bronze", RangedWeaponKind.Crossbow, 1, null, [837, 767, 11165, 11167, 9174], []),
        new(14, "crossbow_standard_blurite", RangedWeaponKind.Crossbow, 2, null, [9176], []),
        new(15, "crossbow_standard_iron", RangedWeaponKind.Crossbow, 3, null, [9177], []),
        new(16, "crossbow_standard_steel", RangedWeaponKind.Crossbow, 4, null, [9179], []),
        new(17, "crossbow_standard_black", RangedWeaponKind.Crossbow, 5, null, [13081], []),
        new(18, "crossbow_standard_mithril", RangedWeaponKind.Crossbow, 6, null, [9181], []),
        new(19, "crossbow_standard_adamant", RangedWeaponKind.Crossbow, 7, null, [9183], []),
        new(20, "crossbow_standard_rune", RangedWeaponKind.Crossbow, 8, null, [9185, 13530, 18357, 18358], [RangedAmmoFamily.BroadTippedBolt]),
        new(21, "crossbow_dorgeshuun", RangedWeaponKind.Crossbow, 3, null, [8880], [RangedAmmoFamily.BoneBolt]),
        new(22, "crossbow_zaniks", RangedWeaponKind.Crossbow, 7, null, [14684], [RangedAmmoFamily.BoneBolt]),
        new(23, "crossbow_hunters", RangedWeaponKind.Crossbow, null, null, [10156], [RangedAmmoFamily.KebbitBolt, RangedAmmoFamily.LongKebbitBolt]),
        new(24, "crossbow_karils", RangedWeaponKind.Crossbow, null, null, [4734, 4934, 4935, 4936, 4937, 4938], [RangedAmmoFamily.BoltRack])
    ];

    private readonly HagalazDbContext _context;
    private readonly ILogger<RangedEquipmentDefinitionSeeder> _logger;

    public RangedEquipmentDefinitionSeeder(HagalazDbContext context, ILogger<RangedEquipmentDefinitionSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public static IReadOnlyList<CombatRangedAmmoDefinition> CreateAmmoDefinitions()
    {
        var definitions = new List<CombatRangedAmmoDefinition>();
        foreach (var spec in _ammoSpecs)
        {
            foreach (var itemId in spec.ItemIds)
            {
                definitions.Add(new CombatRangedAmmoDefinition
                {
                    ItemId = itemId,
                    AmmoKind = (byte)spec.Kind,
                    Family = (ushort)spec.Family,
                    StandardTier = spec.StandardTier,
                    ActivationChance = _activationChances.TryGetValue(itemId, out var chance) ? chance : null
                });
            }
        }

        return definitions;
    }

    public static IReadOnlyList<CombatRangedCompatibilityProfile> CreateProfiles()
    {
        var profiles = new List<CombatRangedCompatibilityProfile>(_profileSpecs.Length);
        foreach (var spec in _profileSpecs)
        {
            profiles.Add(new CombatRangedCompatibilityProfile
            {
                ProfileId = spec.ProfileId,
                Name = spec.Name,
                WeaponKind = (byte)spec.WeaponKind,
                MaxStandardTier = spec.MaxStandardTier,
                SelfAmmoFamily = spec.SelfAmmoFamily.HasValue ? (ushort)spec.SelfAmmoFamily.Value : null,
                Weapons =
                [
                    .. spec.WeaponItemIds.Select(weaponItemId => new CombatRangedCompatibilityProfileWeapon
                    {
                        WeaponItemId = weaponItemId,
                        ProfileId = spec.ProfileId
                    })
                ],
                Exceptions =
                [
                    .. spec.ExceptionFamilies.Select(family => new CombatRangedCompatibilityProfileException
                    {
                        ProfileId = spec.ProfileId,
                        AmmoFamily = (ushort)family
                    })
                ]
            });
        }

        return profiles;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingAmmoIds = await _context.CombatRangedAmmoDefinitions
            .Select(definition => definition.ItemId)
            .ToHashSetAsync(cancellationToken);

        var addedAmmoCount = 0;
        foreach (var ammo in CreateAmmoDefinitions())
        {
            if (existingAmmoIds.Contains(ammo.ItemId))
            {
                continue;
            }

            _context.CombatRangedAmmoDefinitions.Add(ammo);
            addedAmmoCount++;
        }

        var existingProfileIds = await _context.CombatRangedCompatibilityProfiles
            .Select(profile => profile.ProfileId)
            .ToHashSetAsync(cancellationToken);

        var missingProfiles = CreateProfiles()
            .Where(profile => !existingProfileIds.Contains(profile.ProfileId))
            .ToArray();

        var addedProfileCount = 0;
        if (missingProfiles.Length > 0)
        {
            var existingWeaponIds = await _context.CombatRangedCompatibilityProfileWeapons
                .Select(weapon => weapon.WeaponItemId)
                .ToHashSetAsync(cancellationToken);

            foreach (var profile in missingProfiles)
            {
                profile.Weapons = profile.Weapons
                    .Where(weapon => !existingWeaponIds.Contains(weapon.WeaponItemId))
                    .ToList();
                _context.CombatRangedCompatibilityProfiles.Add(profile);
                addedProfileCount++;
            }
        }

        if (addedAmmoCount == 0 && addedProfileCount == 0)
        {
            return;
        }

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Seeded {AmmoCount} ranged ammunition definitions and {ProfileCount} ranged compatibility profiles.",
            addedAmmoCount,
            addedProfileCount);
    }
}
