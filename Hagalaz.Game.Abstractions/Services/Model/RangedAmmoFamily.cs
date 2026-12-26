using System;
using System.Collections.Frozen;
using System.Collections.Generic;

namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Value object identifying a ranged ammunition family, including self-ammunition bows.
/// </summary>
public readonly record struct RangedAmmoFamily
{
    private readonly record struct FamilyMetadata(
        RangedAmmoFamily Family,
        RangedAmmoKind AmmoKind,
        bool IsSelfAmmunition,
        bool IsFireArrow);

    private readonly string? _value;

    private RangedAmmoFamily(string value) => _value = value;

    public string Value => _value ?? string.Empty;

    public bool IsNone => string.IsNullOrEmpty(_value);

    public static RangedAmmoFamily None => default;

    // Standard arrows
    public static RangedAmmoFamily BronzeArrow { get; } = new("BronzeArrow");
    public static RangedAmmoFamily IronArrow { get; } = new("IronArrow");
    public static RangedAmmoFamily SteelArrow { get; } = new("SteelArrow");
    public static RangedAmmoFamily MithrilArrow { get; } = new("MithrilArrow");
    public static RangedAmmoFamily AdamantineArrow { get; } = new("AdamantineArrow");
    public static RangedAmmoFamily RuneArrow { get; } = new("RuneArrow");
    public static RangedAmmoFamily DragonArrow { get; } = new("DragonArrow");

    // Brutal arrows
    public static RangedAmmoFamily BrutalBronzeArrow { get; } = new("BrutalBronzeArrow");
    public static RangedAmmoFamily BrutalIronArrow { get; } = new("BrutalIronArrow");
    public static RangedAmmoFamily BrutalSteelArrow { get; } = new("BrutalSteelArrow");
    public static RangedAmmoFamily BrutalBlackArrow { get; } = new("BrutalBlackArrow");
    public static RangedAmmoFamily BrutalMithrilArrow { get; } = new("BrutalMithrilArrow");
    public static RangedAmmoFamily BrutalAdamantineArrow { get; } = new("BrutalAdamantineArrow");
    public static RangedAmmoFamily BrutalRuneArrow { get; } = new("BrutalRuneArrow");

    // Fire arrows
    public static RangedAmmoFamily FireBronzeArrow { get; } = new("FireBronzeArrow");
    public static RangedAmmoFamily FireIronArrow { get; } = new("FireIronArrow");
    public static RangedAmmoFamily FireSteelArrow { get; } = new("FireSteelArrow");
    public static RangedAmmoFamily FireMithrilArrow { get; } = new("FireMithrilArrow");
    public static RangedAmmoFamily FireAdamantineArrow { get; } = new("FireAdamantineArrow");
    public static RangedAmmoFamily FireRuneArrow { get; } = new("FireRuneArrow");
    public static RangedAmmoFamily FireDragonArrow { get; } = new("FireDragonArrow");

    // Special and self arrows
    public static RangedAmmoFamily CrystalBowInfinite { get; } = new("CrystalBowInfinite");
    public static RangedAmmoFamily ZaryteBowInfinite { get; } = new("ZaryteBowInfinite");
    public static RangedAmmoFamily IceArrow { get; } = new("IceArrow");
    public static RangedAmmoFamily OgreArrow { get; } = new("OgreArrow");
    public static RangedAmmoFamily TrainingArrow { get; } = new("TrainingArrow");
    public static RangedAmmoFamily BroadArrow { get; } = new("BroadArrow");
    public static RangedAmmoFamily SaradominArrow { get; } = new("SaradominArrow");
    public static RangedAmmoFamily GuthixArrow { get; } = new("GuthixArrow");
    public static RangedAmmoFamily ZamorakArrow { get; } = new("ZamorakArrow");

    // Standard bolts
    public static RangedAmmoFamily BronzeBolt { get; } = new("BronzeBolt");
    public static RangedAmmoFamily BluriteBolt { get; } = new("BluriteBolt");
    public static RangedAmmoFamily SilverBolt { get; } = new("SilverBolt");
    public static RangedAmmoFamily IronBolt { get; } = new("IronBolt");
    public static RangedAmmoFamily SteelBolt { get; } = new("SteelBolt");
    public static RangedAmmoFamily BlackBolt { get; } = new("BlackBolt");
    public static RangedAmmoFamily MithrilBolt { get; } = new("MithrilBolt");
    public static RangedAmmoFamily AdamantineBolt { get; } = new("AdamantineBolt");
    public static RangedAmmoFamily RuniteBolt { get; } = new("RuniteBolt");

    // Special bolts
    public static RangedAmmoFamily BoneBolt { get; } = new("BoneBolt");
    public static RangedAmmoFamily BarbedBolt { get; } = new("BarbedBolt");
    public static RangedAmmoFamily MithrilGrapple { get; } = new("MithrilGrapple");
    public static RangedAmmoFamily BoltRack { get; } = new("BoltRack");
    public static RangedAmmoFamily BroadTippedBolt { get; } = new("BroadTippedBolt");
    public static RangedAmmoFamily KebbitBolt { get; } = new("KebbitBolt");
    public static RangedAmmoFamily LongKebbitBolt { get; } = new("LongKebbitBolt");

    // Bane bolts
    public static RangedAmmoFamily AbyssalbaneBolt { get; } = new("AbyssalbaneBolt");
    public static RangedAmmoFamily BasiliskbaneBolt { get; } = new("BasiliskbaneBolt");
    public static RangedAmmoFamily DragonbaneBolt { get; } = new("DragonbaneBolt");
    public static RangedAmmoFamily WallasalkibaneBolt { get; } = new("WallasalkibaneBolt");

    private static readonly FrozenDictionary<string, FamilyMetadata> _knownFamilies = CreateKnownFamilies();

    private static FrozenDictionary<string, FamilyMetadata> CreateKnownFamilies()
    {
        var entries = new Dictionary<string, FamilyMetadata>(StringComparer.Ordinal);

        void Register(RangedAmmoFamily family, RangedAmmoKind kind, bool isSelfAmmunition = false, bool isFireArrow = false) =>
            entries.Add(family.Value, new FamilyMetadata(family, kind, isSelfAmmunition, isFireArrow));

        // Standard arrows
        Register(BronzeArrow, RangedAmmoKind.Arrow);
        Register(IronArrow, RangedAmmoKind.Arrow);
        Register(SteelArrow, RangedAmmoKind.Arrow);
        Register(MithrilArrow, RangedAmmoKind.Arrow);
        Register(AdamantineArrow, RangedAmmoKind.Arrow);
        Register(RuneArrow, RangedAmmoKind.Arrow);
        Register(DragonArrow, RangedAmmoKind.Arrow);

        // Brutal arrows
        Register(BrutalBronzeArrow, RangedAmmoKind.Arrow);
        Register(BrutalIronArrow, RangedAmmoKind.Arrow);
        Register(BrutalSteelArrow, RangedAmmoKind.Arrow);
        Register(BrutalBlackArrow, RangedAmmoKind.Arrow);
        Register(BrutalMithrilArrow, RangedAmmoKind.Arrow);
        Register(BrutalAdamantineArrow, RangedAmmoKind.Arrow);
        Register(BrutalRuneArrow, RangedAmmoKind.Arrow);

        // Fire arrows
        Register(FireBronzeArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireIronArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireSteelArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireMithrilArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireAdamantineArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireRuneArrow, RangedAmmoKind.Arrow, isFireArrow: true);
        Register(FireDragonArrow, RangedAmmoKind.Arrow, isFireArrow: true);

        // Special and self arrows
        Register(CrystalBowInfinite, RangedAmmoKind.Arrow, isSelfAmmunition: true);
        Register(ZaryteBowInfinite, RangedAmmoKind.Arrow, isSelfAmmunition: true);
        Register(IceArrow, RangedAmmoKind.Arrow);
        Register(OgreArrow, RangedAmmoKind.Arrow);
        Register(TrainingArrow, RangedAmmoKind.Arrow);
        Register(BroadArrow, RangedAmmoKind.Arrow);
        Register(SaradominArrow, RangedAmmoKind.Arrow);
        Register(GuthixArrow, RangedAmmoKind.Arrow);
        Register(ZamorakArrow, RangedAmmoKind.Arrow);

        // Standard bolts
        Register(BronzeBolt, RangedAmmoKind.Bolt);
        Register(BluriteBolt, RangedAmmoKind.Bolt);
        Register(SilverBolt, RangedAmmoKind.Bolt);
        Register(IronBolt, RangedAmmoKind.Bolt);
        Register(SteelBolt, RangedAmmoKind.Bolt);
        Register(BlackBolt, RangedAmmoKind.Bolt);
        Register(MithrilBolt, RangedAmmoKind.Bolt);
        Register(AdamantineBolt, RangedAmmoKind.Bolt);
        Register(RuniteBolt, RangedAmmoKind.Bolt);

        // Special bolts
        Register(BoneBolt, RangedAmmoKind.Bolt);
        Register(BarbedBolt, RangedAmmoKind.Bolt);
        Register(MithrilGrapple, RangedAmmoKind.Bolt);
        Register(BoltRack, RangedAmmoKind.Bolt);
        Register(BroadTippedBolt, RangedAmmoKind.Bolt);
        Register(KebbitBolt, RangedAmmoKind.Bolt);
        Register(LongKebbitBolt, RangedAmmoKind.Bolt);

        // Bane bolts
        Register(AbyssalbaneBolt, RangedAmmoKind.Bolt);
        Register(BasiliskbaneBolt, RangedAmmoKind.Bolt);
        Register(DragonbaneBolt, RangedAmmoKind.Bolt);
        Register(WallasalkibaneBolt, RangedAmmoKind.Bolt);

        return entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public bool IsSelfAmmunition =>
        _value is not null && _knownFamilies.TryGetValue(_value, out var metadata) && metadata.IsSelfAmmunition;

    public bool IsFireArrow =>
        _value is not null && _knownFamilies.TryGetValue(_value, out var metadata) && metadata.IsFireArrow;

    public RangedAmmoKind? AmmoKind =>
        _value is not null && _knownFamilies.TryGetValue(_value, out var metadata) ? metadata.AmmoKind : null;

    public static bool TryParse(string? value, out RangedAmmoFamily family)
    {
        if (value is not null && _knownFamilies.TryGetValue(value, out var metadata))
        {
            family = metadata.Family;
            return true;
        }

        family = None;
        return false;
    }

    public bool Equals(RangedAmmoFamily other) => string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value;
}
