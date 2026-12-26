using Hagalaz.Cache.Types;
using Hagalaz.Services.GameWorld.Data.Model;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class ItemDefinitionMappingTests
{
    [TestMethod]
    public void Cache_item_type_maps_to_concrete_item_definition()
    {
        var source = new ItemType(995) { Name = "Coins", Value = 1, StackableType = 1 };

        var definition = new ItemDefinition(source);

        Assert.AreEqual(995, definition.Id);
        Assert.AreEqual("Coins", definition.Name);
        Assert.AreEqual(1, definition.StackableType);
        Assert.AreEqual("It's an item.", definition.Examine);
    }

    [TestMethod]
    public void Database_overlay_preserves_cache_fields_and_applies_server_fields()
    {
        var definition = new ItemDefinition(new ItemType(4151) { Name = "Abyssal whip" });
        definition.ApplyDatabaseDefinition(new Hagalaz.Data.Entities.ItemDefinition
        {
            Id = 4151,
            Examine = "A weapon from the abyss.",
            TradePrice = 1000,
            LowAlchemyValue = 200,
            HighAlchemyValue = 300,
            Tradeable = 1,
            Weight = 0.5m
        });

        Assert.AreEqual("Abyssal whip", definition.Name);
        Assert.AreEqual("A weapon from the abyss.", definition.Examine);
        Assert.AreEqual(1000, definition.TradeValue);
        Assert.AreEqual(200, definition.LowAlchemyValue);
        Assert.AreEqual(300, definition.HighAlchemyValue);
        Assert.IsTrue(definition.Tradeable);
        Assert.AreEqual(0.5d, definition.Weight);
    }
}
