using Hagalaz.Game.Abstractions.Builders.Widget;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Scripts.Model.Widgets;
using Hagalaz.Game.Scripts.Skills.Smithing;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Skills.Smithing;

[TestClass]
public sealed class SmithingInteractionTests
{
    [TestMethod]
    public void Smelt_WhenBluriteAndIronOresArePresent_PreservesLegacyProductSequence()
    {
        var inventory = new ComposedTestContainer(28);
        inventory.SetItem(0, SkillTaskTestSupport.CreateItem(668, 1));
        inventory.SetItem(1, SkillTaskTestSupport.CreateItem(440, 1));

        var context = Substitute.For<ICharacterContext>();
        var character = Substitute.For<ICharacter>();
        context.Character.Returns(character);
        var accessor = Substitute.For<ICharacterContextAccessor>();
        accessor.Context.Returns(context);
        character.Inventory.Returns(inventory);

        var widgets = Substitute.For<IWidgetContainer>();
        widgets.GetOpenWidget(Arg.Any<int>()).Returns(Substitute.For<IWidget>());
        widgets.OpenWidget(Arg.Any<int>(), Arg.Any<IWidget>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<IWidgetScript>(), Arg.Any<bool>())
            .Returns(true);
        character.Widgets.Returns(widgets);

        var smithing = Substitute.For<ISmithingService>();
        smithing.FindAll().Returns(
        [
            Definition(2349, new ItemDto(436), new ItemDto(438)),
            Definition(9467, new ItemDto(668)),
            Definition(2351, new ItemDto(440))
        ]);
        var itemService = Substitute.For<IItemService>();
        var dialogue = new InteractiveDialogueScript(accessor, itemService, Substitute.For<IWidgetOptionBuilder>());
        var provider = Substitute.For<IServiceProvider>();
        provider.GetService(typeof(ISmithingService)).Returns(smithing);
        provider.GetService(typeof(IItemService)).Returns(itemService);
        provider.GetService(typeof(InteractiveDialogueScript)).Returns(dialogue);
        provider.GetService(typeof(DefaultDialogueScript)).Returns(new DefaultDialogueScript(accessor));
        character.ServiceProvider.Returns(provider);

        Hagalaz.Game.Scripts.Skills.Smithing.Smithing.Smelt(character);

        CollectionAssert.AreEqual(new[] { 9467, 2351 }, dialogue.ProductIds);
    }

    private static SmithingDto Definition(int barId, params ItemDto[] ores) => new()
    {
        BarId = barId,
        RequiredSmithingLevel = 1,
        SmeltingExperience = 0,
        ForgingExperience = 0,
        RequiredOres = ores,
        ForgingOptions = []
    };
}
