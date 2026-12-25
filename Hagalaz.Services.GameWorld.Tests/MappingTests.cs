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

    [TestMethod]
    public void CharacterModelMappings_ToMessageStatistics_RoundsFractionalXpAndCopiesArrays()
    {
        var xpCounters = new[] { 10, 20 };
        var trackedXpCounters = new[] { 1, 2 };
        var enabledXpCounters = new[] { true, false };
        var targetSkillLevels = new[] { 99 };
        var targetSkillExperiences = new[] { 13034431.0 };
        var hydrated = new Hagalaz.Services.GameWorld.Logic.Characters.Model.HydratedStatisticsDto
        {
            AttackExp = 13.5,
            DungeoneeringExp = 12.5,
            XpCounters = xpCounters,
            TrackedXpCounters = trackedXpCounters,
            EnabledXpCounters = enabledXpCounters,
            TargetSkillLevels = targetSkillLevels,
            TargetSkillExperiences = targetSkillExperiences
        };

        var dto = CharacterModelMappings.ToMessage(hydrated);

        xpCounters[0] = 999;
        trackedXpCounters[0] = 999;
        enabledXpCounters[0] = false;
        targetSkillLevels[0] = 1;
        targetSkillExperiences[0] = 0.0;

        Assert.AreEqual(14, dto.AttackExp);
        Assert.AreEqual(12, dto.DungeoneeringExp);
        CollectionAssert.AreEqual(new[] { 10, 20 }, dto.XpCounters);
        CollectionAssert.AreEqual(new[] { 1, 2 }, dto.TrackedXpCounters);
        CollectionAssert.AreEqual(new[] { true, false }, dto.EnabledXpCounters);
        CollectionAssert.AreEqual(new[] { 99 }, dto.TargetSkillLevels);
        CollectionAssert.AreEqual(new[] { 13034431.0 }, dto.TargetSkillExperiences);
    }

    [TestMethod]
    public void CharacterModelMappings_ToMessageItemAppearances_CopiesArrays()
    {
        var maleModels = new[] { 1, 2, 3 };
        var femaleModels = new[] { 4, 5, 6 };
        var modelColors = new[] { 7, 8 };
        var textureColors = new[] { 9, 10 };
        var hydrated = new Hagalaz.Services.GameWorld.Logic.Characters.Model.HydratedItemAppearanceCollectionDto
        {
            Appearances =
            [
                new Hagalaz.Services.GameWorld.Logic.Characters.Model.HydratedItemAppearanceDto
                {
                    Id = 4151,
                    MaleModels = maleModels,
                    FemaleModels = femaleModels,
                    ModelColors = modelColors,
                    TextureColors = textureColors
                }
            ]
        };

        var dto = CharacterModelMappings.ToMessage(hydrated);

        maleModels[0] = 999;
        femaleModels[0] = 999;
        modelColors[0] = 999;
        textureColors[0] = 999;

        var appearance = dto.Appearances.Single();
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, appearance.MaleModels);
        CollectionAssert.AreEqual(new[] { 4, 5, 6 }, appearance.FemaleModels);
        CollectionAssert.AreEqual(new[] { 7, 8 }, appearance.ModelColors);
        CollectionAssert.AreEqual(new[] { 9, 10 }, appearance.TextureColors);
    }
}
