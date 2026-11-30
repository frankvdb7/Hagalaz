using Hagalaz.Game.Abstractions.Logic.Loot;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Skills.Thieving;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Thieving;

[TestClass]
public sealed class ThievingDefinitionUsageTests
{
    [TestMethod]
    [DataRow(11, 1, 5074)]
    [DataRow(21, 11, 5075)]
    [DataRow(31, 21, 5078)]
    [DataRow(31, 10, 5074)]
    public void PickpocketTask_UsesConfiguredExtraLootThresholds(int thievingLevel, int agilityLevel, int animationId)
    {
        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(thievingLevel);
        statistics.GetSkillLevel(StatisticsConstants.Agility).Returns(agilityLevel);
        var npc = Substitute.For<INpc>();
        npc.Name.Returns("Man");

        _ = new StandardPickPocketTask(performer, npc, new ThievingPickpocketDefinitionDto
        {
            DefinitionId = 1,
            NpcId = 1,
            RequiredLevel = 1,
            Experience = 8.0,
            FailureDamage = 10,
            ExtraLootThievingLevel = 11,
            ExtraLootAgilityLevel = 1
        }, 1, 2);

        performer.Received(1).QueueAnimation(Arg.Is<IAnimation>(animation => animation != null && animation.Id == animationId));
    }

    [TestMethod]
    public async Task Pickpocket_WhenBelowDefinitionLevel_DoesNotQueueTask()
    {
        var performer = Substitute.For<ICharacter>();
        var statistics = Substitute.For<ICharacterStatistics>();
        performer.Statistics.Returns(statistics);
        statistics.GetSkillLevel(StatisticsConstants.Thieving).Returns(0);
        var npcDefinition = Substitute.For<INpcDefinition>();
        npcDefinition.PickPocketingLootTableId.Returns(123);
        var npc = Substitute.For<INpc>();
        npc.Definition.Returns(npcDefinition);
        var lootService = Substitute.For<ILootService>();
        lootService.FindGameObjectLootTable(123).Returns(Task.FromResult<ILootTable?>(Substitute.For<ILootTable>()));
        await using var provider = new ServiceCollection().AddSingleton(lootService).BuildServiceProvider();
        performer.ServiceProvider.Returns(provider);

        await Hagalaz.Game.Scripts.Skills.Thieving.Thieving.PickPocket(performer, npc, new ThievingPickpocketDefinitionDto
        {
            DefinitionId = 1,
            NpcId = 1,
            RequiredLevel = 1,
            Experience = 8.0,
            FailureDamage = 10,
            ExtraLootThievingLevel = 11,
            ExtraLootAgilityLevel = 1
        });

        performer.Received().SendChatMessage(Arg.Is<string>(message => message != null && message.Contains("need a thieving level")));
        performer.DidNotReceive().QueueTask(Arg.Any<ITaskItem>());
    }
}
