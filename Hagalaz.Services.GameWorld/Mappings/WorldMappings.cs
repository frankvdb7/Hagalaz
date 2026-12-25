using Hagalaz.Game.Messages;
using Hagalaz.Game.Messages.Protocol;
using Hagalaz.Services.GameWorld.Services.Model;
using StoreWorldInfo = Hagalaz.Services.GameWorld.Store.Model.WorldInfo;
using WorldEntity = Hagalaz.Data.Entities.World;

namespace Hagalaz.Services.GameWorld;

internal static class WorldMappings
{
    public static SetWorldInfoMessage.WorldLocationInfoDto ToProtocolLocation(WorldLocationInfo src) => new()
    {
        Name = src.Name,
        Flag = src.Flag
    };

    public static SetWorldInfoMessage.WorldSettingsInfoDto ToProtocolSettings(WorldSettingsInfo src) => new()
    {
        IsMembersOnly = src.IsMembersOnly,
        IsQuickChatEnabled = src.IsQuickChatEnabled,
        IsPvP = src.IsPvP,
        IsLootShareEnabled = src.IsLootShareEnabled,
        IsHighlighted = src.IsHighLighted
    };

    public static SetWorldInfoMessage.WorldInfoDto ToProtocolWorldInfo(WorldInfo src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        IpAddress = src.IpAddress,
        Location = ToProtocolLocation(src.Location),
        Settings = ToProtocolSettings(src.Settings)
    };

    public static SetWorldInfoMessage.WorldCharacterInfoDto ToProtocolCharacterInfo(WorldCharacterInfo src) => new()
    {
        Id = src.Id,
        Online = src.Online,
        CharacterCount = src.CharacterCount
    };

    public static StoreWorldInfo ToStoreWorldInfo(WorldInfo src) => new()
    {
        Id = src.Id,
        Name = src.Name,
        IpAddress = src.IpAddress,
        Port = src.Port,
        Location = new StoreWorldInfo.WorldLocationInfo { Name = src.Location.Name, Flag = src.Location.Flag },
        Settings = new StoreWorldInfo.WorldSettingsInfo
        {
            IsMembersOnly = src.Settings.IsMembersOnly,
            IsQuickChatEnabled = src.Settings.IsQuickChatEnabled,
            IsPvP = src.Settings.IsPvP,
            IsLootShareEnabled = src.Settings.IsLootShareEnabled,
            IsHighlighted = src.Settings.IsHighLighted
        }
    };

    public static WorldInfo ToServiceWorldInfo(StoreWorldInfo src) => CreateWorldInfo(
        src.Id, src.Name, src.IpAddress, src.Port, src.Location.Name, src.Location.Flag,
        src.Settings.IsMembersOnly, src.Settings.IsQuickChatEnabled, src.Settings.IsPvP,
        src.Settings.IsLootShareEnabled, src.Settings.IsHighlighted);

    public static WorldCharacterInfo ToServiceCharacterInfo(StoreWorldInfo src) => new(src.Id, src.CharacterCount, src.Online);

    public static WorldInfo ToServiceWorldInfo(WorldOnlineMessage src) => CreateWorldInfo(
        src.Id, src.Name, src.IpAddress, src.Port, src.Location.Name, src.Location.Flag,
        src.Settings.IsMembersOnly, src.Settings.IsQuickChatEnabled, src.Settings.IsPvP,
        src.Settings.IsLootShareEnabled, src.Settings.IsHighLighted);

    private static WorldInfo CreateWorldInfo(
        int id,
        string name,
        string ipAddress,
        int port,
        string locationName,
        int locationFlag,
        bool isMembersOnly,
        bool isQuickChatEnabled,
        bool isPvP,
        bool isLootShareEnabled,
        bool isHighLighted) => new()
    {
        Id = id,
        Name = name,
        IpAddress = ipAddress,
        Port = port,
        Location = new WorldLocationInfo(locationName, locationFlag),
        Settings = new WorldSettingsInfo
        {
            IsMembersOnly = isMembersOnly,
            IsQuickChatEnabled = isQuickChatEnabled,
            IsPvP = isPvP,
            IsLootShareEnabled = isLootShareEnabled,
            IsHighLighted = isHighLighted
        }
    };

    public static WorldOnlineMessage.WorldSettings ToOnlineSettings(WorldEntity src) => new()
    {
        IsMembersOnly = src.MembersOnly == 1,
        IsHighLighted = src.Highlight == 1,
        IsPvP = src.HighRisk == 1,
        IsQuickChatEnabled = src.QuickChatAllowed == 1,
        IsLootShareEnabled = src.LootShareAllowed == 1
    };

    public static WorldOnlineMessage.WorldLocation ToOnlineLocation(WorldEntity src) => new()
    {
        Name = "Local",
        Flag = src.Country
    };
}
