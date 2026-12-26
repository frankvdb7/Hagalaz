using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class AgilityMappingTests
{
    [TestMethod]
    public async Task LoadAsync_MapsObstaclesAndCoursesByIdentity()
    {
        var obstacles = Substitute.For<IAgilityObstacleDefinitionRepository>();
        obstacles.FindAll().Returns(new TestAsyncEnumerable<SkillsAgilityObstacleDefinition>([
            new SkillsAgilityObstacleDefinition { ObjectId = 69506, Experience = 25m, RequiredLevel = 85 }
        ]));
        var courses = Substitute.For<IAgilityCourseDefinitionRepository>();
        courses.FindAll().Returns(new TestAsyncEnumerable<SkillsAgilityCourseDefinition>([
            new SkillsAgilityCourseDefinition { Id = 1, CompletionExperience = 39m },
            new SkillsAgilityCourseDefinition { Id = 2, CompletionExperience = 605m }
        ]));
        using var provider = new ServiceCollection()
            .AddSingleton(obstacles)
            .AddSingleton(courses)
            .BuildServiceProvider();
        var service = new AgilityService(provider);

        await service.LoadAsync();

        var obstacle = service.FindObstacleByObjectId(69506);
        Assert.IsNotNull(obstacle);
        Assert.AreEqual(25d, obstacle.Experience);
        Assert.AreEqual(85, obstacle.RequiredLevel);
        Assert.AreEqual(39d, service.FindCourseById(AgilityCourseId.GnomeBasic)?.CompletionExperience);
        Assert.AreEqual(605d, service.FindCourseById(AgilityCourseId.GnomeAdvanced)?.CompletionExperience);
    }
}
