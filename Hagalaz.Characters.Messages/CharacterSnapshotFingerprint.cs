using System.Security.Cryptography;
using System.Text.Json;

namespace Hagalaz.Characters.Messages;

public static class CharacterSnapshotFingerprint
{
    public static string Compute(ICharacterPersistenceMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var content = new
        {
            message.MasterId,
            message.Appearance,
            message.Details,
            message.Statistics,
            message.ItemCollection,
            message.Familiar,
            message.Music,
            message.Farming,
            message.Slayer,
            message.Notes,
            message.Profile,
            message.ItemAppearanceCollection,
            message.State
        };

        if (message.HousePlan is { } plan)
        {
            var expanded = JsonSerializer.SerializeToUtf8Bytes(new { Snapshot = content, HousePlan = plan });
            return Convert.ToHexString(SHA256.HashData(expanded));
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(content);
        if (message.HouseLayout is { } houseLayout)
        {
            // Existing queued snapshots must keep their original fingerprints.
            Array.Resize(ref payload, payload.Length + 1);
            payload[^1] = (byte)houseLayout;
        }

        return Convert.ToHexString(SHA256.HashData(payload));
    }
}
