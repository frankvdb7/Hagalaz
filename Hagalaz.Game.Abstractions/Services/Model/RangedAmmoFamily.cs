namespace Hagalaz.Game.Abstractions.Services.Model;

/// <summary>
/// Stable server-owned identifiers for ranged ammunition families, including self-ammunition bows.
/// Arrow families occupy values below 100; bolt families occupy values 100 and above.
/// </summary>
public enum RangedAmmoFamily : ushort
{
    None = 0,

    // Standard arrows
    BronzeArrow = 1,
    IronArrow = 2,
    SteelArrow = 3,
    MithrilArrow = 4,
    AdamantineArrow = 5,
    RuneArrow = 6,
    DragonArrow = 7,

    // Brutal arrows
    BrutalBronzeArrow = 10,
    BrutalIronArrow = 11,
    BrutalSteelArrow = 12,
    BrutalBlackArrow = 13,
    BrutalMithrilArrow = 14,
    BrutalAdamantineArrow = 15,
    BrutalRuneArrow = 16,

    // Fire arrows
    FireBronzeArrow = 20,
    FireIronArrow = 21,
    FireSteelArrow = 22,
    FireMithrilArrow = 23,
    FireAdamantineArrow = 24,
    FireRuneArrow = 25,
    FireDragonArrow = 26,

    // Special and self arrows
    CrystalBowInfinite = 30,
    ZaryteBowInfinite = 31,
    IceArrow = 32,
    OgreArrow = 33,
    TrainingArrow = 34,
    BroadArrow = 35,
    SaradominArrow = 36,
    GuthixArrow = 37,
    ZamorakArrow = 38,

    // Standard bolts
    BronzeBolt = 101,
    BluriteBolt = 102,
    SilverBolt = 103,
    IronBolt = 104,
    SteelBolt = 105,
    BlackBolt = 106,
    MithrilBolt = 107,
    AdamantineBolt = 108,
    RuniteBolt = 109,

    // Special bolts
    BoneBolt = 110,
    BarbedBolt = 111,
    MithrilGrapple = 112,
    BoltRack = 113,
    BroadTippedBolt = 114,
    KebbitBolt = 115,
    LongKebbitBolt = 116,

    // Bane bolts
    AbyssalbaneBolt = 120,
    BasiliskbaneBolt = 121,
    DragonbaneBolt = 122,
    WallasalkibaneBolt = 123
}
