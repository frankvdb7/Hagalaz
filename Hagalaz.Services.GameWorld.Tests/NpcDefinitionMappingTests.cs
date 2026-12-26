using Hagalaz.Cache.Types;
using Hagalaz.Services.GameWorld.Data.Model;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class NpcDefinitionMappingTests
{
    [TestMethod]
    public void Cache_npc_type_maps_to_concrete_npc_definition()
    {
        var definition = new NpcDefinition(new NpcType(1));

        Assert.AreEqual(1, definition.Id);
        Assert.AreEqual("null", definition.DisplayName);
    }
}
