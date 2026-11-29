using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Smithing;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Smithing;

[TestClass]
public sealed class RawOreScriptFactoryTests
{
    [TestMethod]
    public async Task GetScripts_RegistersEachOreFromPersistedDefinitionsOnce()
    {
        var smithingService = Substitute.For<ISmithingService>();
        smithingService.FindAll().Returns(
        [
            NewDefinition(2349, new ItemDto(436), new ItemDto(438)),
            NewDefinition(2353, new ItemDto(440), new ItemDto(453, 2)),
            NewDefinition(21783, new ItemDto(21779))
        ]);
        var factory = new RawOreScriptFactory(smithingService);
        var scripts = new List<(int itemId, Type scriptType)>();

        await foreach (var script in factory.GetScripts())
        {
            scripts.Add(script);
        }

        CollectionAssert.AreEqual(new[] { 436, 438, 440, 453, 21779 }, scripts.Select(script => script.itemId).ToArray());
        Assert.IsTrue(scripts.All(script => script.scriptType == typeof(RawOre)));
    }

    private static SmithingDto NewDefinition(int barId, params ItemDto[] ores) => new()
    {
        BarId = barId,
        RequiredSmithingLevel = 1,
        SmeltingExperience = 0,
        ForgingExperience = 0,
        RequiredOres = ores,
        ForgingOptions = []
    };
}
