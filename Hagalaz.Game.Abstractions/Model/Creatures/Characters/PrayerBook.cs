using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hagalaz.Game.Abstractions.Model.Creatures.Characters;

/// <summary>
/// Value object identifying the prayer book a character is using.
/// </summary>
[JsonConverter(typeof(PrayerBookJsonConverter))]
public readonly record struct PrayerBook
{
    private readonly byte _code;

    private PrayerBook(byte code) => _code = code;

    /// <summary>
    /// Gets the standard prayer book.
    /// </summary>
    public static PrayerBook StandardBook => default;

    /// <summary>
    /// Gets the Ancient Curses prayer book.
    /// </summary>
    public static PrayerBook CursesBook { get; } = new(1);

    /// <summary>
    /// Gets the canonical persisted key for this prayer book.
    /// </summary>
    public string Value => _code == 1 ? nameof(CursesBook) : nameof(StandardBook);

    /// <summary>
    /// Gets the client configuration value sent for varp <c>1584</c>.
    /// </summary>
    public int ClientConfigValue => _code;

    /// <summary>
    /// Gets the client configuration ID used to publish active prayer bitmasks (<c>1395</c> or <c>1582</c>).
    /// </summary>
    public int ActivationConfigId => _code == 1 ? 1582 : 1395;

    /// <summary>
    /// Gets the number of prayer slots in this prayer book.
    /// </summary>
    public int SlotCount => _code == 1 ? AncientCurses.All.Length : NormalPrayer.All.Length;

    /// <summary>
    /// Attempts to parse a canonical prayer book key using ordinal comparison.
    /// </summary>
    public static bool TryParse(string? value, out PrayerBook book)
    {
        switch (value)
        {
            case nameof(StandardBook):
                book = StandardBook;
                return true;
            case nameof(CursesBook):
                book = CursesBook;
                return true;
            default:
                book = default;
                return false;
        }
    }

    /// <summary>
    /// Attempts to resolve a prayer book from its persisted numeric client configuration value (<c>0</c> or <c>1</c>).
    /// </summary>
    public static bool TryFromConfigValue(int configValue, out PrayerBook book)
    {
        switch (configValue)
        {
            case 0:
                book = StandardBook;
                return true;
            case 1:
                book = CursesBook;
                return true;
            default:
                book = default;
                return false;
        }
    }

    public override string ToString() => Value;

    /// <summary>
    /// Serializes <see cref="PrayerBook"/> as its numeric config value (<c>0</c>/<c>1</c>) and accepts numeric or string keys on read.
    /// </summary>
    public sealed class PrayerBookJsonConverter : JsonConverter<PrayerBook>
    {
        public override PrayerBook Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number &&
                reader.TryGetInt32(out var configValue) &&
                TryFromConfigValue(configValue, out var numericBook))
            {
                return numericBook;
            }

            if (reader.TokenType == JsonTokenType.String &&
                TryParse(reader.GetString(), out var stringBook))
            {
                return stringBook;
            }

            throw new JsonException($"Invalid {nameof(PrayerBook)} JSON value.");
        }

        public override void Write(Utf8JsonWriter writer, PrayerBook value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(value.ClientConfigValue);
    }
}
