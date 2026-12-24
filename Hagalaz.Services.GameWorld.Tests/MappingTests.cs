using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Messages;
using Hagalaz.Game.Messages.Protocol.Map;
using Hagalaz.Services.GameWorld.Model.Maps.Regions.Updates;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MappingTests
{
    [TestMethod]
    public void RegionUpdateMappings_SwapsProjectileFlyingHeightAdjustmentFlags()
    {
        var projectile = Substitute.For<Hagalaz.Game.Abstractions.Model.IProjectile>();
        projectile.AdjustFromFlyingHeight.Returns(true);
        projectile.AdjustToFlyingHeight.Returns(false);

        var message = (DrawProjectileMessage)RegionUpdateMappings.ToMessage(new DrawProjectileUpdate(projectile));

        Assert.IsFalse(message.AdjustFromFlyingHeight);
        Assert.IsTrue(message.AdjustToFlyingHeight);
    }

    [TestMethod]
    public void WorldMappings_PreservesHighlightedCasingAcrossServiceAndStoreModels()
    {
        var online = new WorldOnlineMessage
        {
            Id = 1,
            Name = "World 1",
            IpAddress = "127.0.0.1",
            Port = 43594,
            CharacterCount = 5,
            Location = new WorldOnlineMessage.WorldLocation { Name = "Local", Flag = 1 },
            Settings = new WorldOnlineMessage.WorldSettings
            {
                IsMembersOnly = true,
                IsQuickChatEnabled = false,
                IsPvP = true,
                IsLootShareEnabled = false,
                IsHighLighted = true
            }
        };

        var serviceInfo = WorldMappings.ToServiceWorldInfo(online);
        var storeInfo = WorldMappings.ToStoreWorldInfo(serviceInfo);
        var roundTrip = WorldMappings.ToServiceWorldInfo(storeInfo);
        var protocol = WorldMappings.ToProtocolWorldInfo(roundTrip);

        Assert.IsTrue(serviceInfo.Settings.IsHighLighted);
        Assert.IsTrue(storeInfo.Settings.IsHighlighted);
        Assert.IsTrue(roundTrip.Settings.IsHighLighted);
        Assert.IsTrue(protocol.Settings.IsHighlighted);
    }

    [TestMethod]
    public void ContactMappings_RejectsUnsignedMasterIdAboveSignedRange()
    {
        var contact = new Hagalaz.Contacts.Messages.Model.ContactDto
        {
            MasterId = (uint)int.MaxValue + 1,
            DisplayName = "Overflow"
        };

        Assert.ThrowsExactly<OverflowException>(() => ContactMappings.ToProtocolContact(contact));
        Assert.ThrowsExactly<OverflowException>(() => ContactMappings.ToFriend(contact));
        Assert.ThrowsExactly<OverflowException>(() => ContactMappings.ToIgnore(contact));
    }

    [TestMethod]
    public void SkillsMappings_BuildsSlayerMasterTableWithEntriesAndModifier()
    {
        var master = new SkillsSlayerMasterDefinition
        {
            NpcId = 8275,
            Name = "Duradel",
            BaseSlayerRewardPoints = 15,
            SkillsSlayerTaskDefinitions =
            [
                new SkillsSlayerTaskDefinition
                {
                    Id = 10,
                    Name = "Abyssal demons",
                    SlayerMasterId = 8275,
                    CombatRequirement = 85,
                    CoinCount = 100,
                    NpcIds = "1615,4158"
                }
            ]
        };

        var table = SkillsMappings.ToSlayerMasterTable(master);

        Assert.AreEqual(8275, table.Id);
        Assert.AreEqual(15, table.BaseSlayerRewardPoints);
        Assert.HasCount(1, table.Entries);
        Assert.HasCount(1, table.Modifiers);
    }

    [TestMethod]
    public void SkillsMappings_BuildsFishingSpotTableWithEntriesModifierAndDefaultCastAnimation()
    {
        var spot = new SkillsFishingSpotDefinition
        {
            Id = 1,
            ClickType = nameof(NpcClickType.Option1Click),
            MinimumLevel = 1,
            ExhaustChance = 0.2m,
            BaseCatchChance = 0.5m,
            RespawnTime = 10m,
            Tool = new SkillsFishingToolDefinition { ItemId = 303, CastAnimationId = null, FishAnimationId = 621 },
            SkillsFishingSpotNpcDefinitions = [new SkillsFishingSpotNpcDefinition { NpcId = 316 }],
            SkillsFishingFishDefinitions = [new SkillsFishingFishDefinition { ItemId = 317, RequiredLevel = 1, Probability = 1m, Experience = 10m }]
        };

        var table = SkillsMappings.ToFishingSpotTable(spot);

        Assert.AreEqual("Fishing spot", table.Name);
        Assert.AreEqual(-1, table.RequiredTool.CastAnimationId);
        Assert.IsTrue(table.NpcIds.Contains(316));
        Assert.HasCount(1, table.Entries);
        Assert.HasCount(1, table.Modifiers);
    }
}
