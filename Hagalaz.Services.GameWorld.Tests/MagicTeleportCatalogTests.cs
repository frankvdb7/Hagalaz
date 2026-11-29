using System.Linq;
using Hagalaz.Data.Entities;
using Hagalaz.Database.Migrations.Seeding;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Services;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MagicTeleportCatalogTests
{
    [TestMethod]
    public void CreateReadModel_MapsAllBooksAndPreservesOverlappingButtonIds()
    {
        var definitions = MagicTeleportCatalog.CreateReadModel(MagicTeleportDefinitionSeeder.CreateDefinitions());

        Assert.AreEqual(26, definitions.Length);
        Assert.AreEqual(8, definitions.Count(definition => definition.SpellBook == MagicBook.StandardBook));
        Assert.AreEqual(8, definitions.Count(definition => definition.SpellBook == MagicBook.AncientBook));
        Assert.AreEqual(10, definitions.Count(definition => definition.SpellBook == MagicBook.LunarBook));

        var standardVarrock = definitions.Single(definition => definition.SpellBook == MagicBook.StandardBook && definition.ButtonId == 40);
        var ancientPaddewwa = definitions.Single(definition => definition.SpellBook == MagicBook.AncientBook && definition.ButtonId == 40);
        var lunarFishingGuild = definitions.Single(definition => definition.SpellBook == MagicBook.LunarBook && definition.ButtonId == 40);
        Assert.AreEqual(3213, standardVarrock.CoordX);
        Assert.AreEqual(3097, ancientPaddewwa.CoordX);
        Assert.AreEqual(2613, lunarFishingGuild.CoordX);
    }

    [TestMethod]
    public void CreateReadModel_PreservesDestinationDistanceLevelExperienceAndRuneCosts()
    {
        var definitions = MagicTeleportCatalog.CreateReadModel(MagicTeleportDefinitionSeeder.CreateDefinitions());
        var camelot = definitions.Single(definition => definition.SpellBook == MagicBook.StandardBook && definition.ButtonId == 51);

        Assert.AreEqual(2757, camelot.CoordX);
        Assert.AreEqual(3478, camelot.CoordY);
        Assert.AreEqual(0, camelot.CoordZ);
        Assert.AreEqual(3, camelot.Distance);
        Assert.AreEqual(45, camelot.RequiredLevel);
        Assert.AreEqual(55.5, camelot.Experience);
        CollectionAssert.AreEqual(new[] { RuneType.Law, RuneType.Air }, camelot.RequiredRunes.ToArray());
        CollectionAssert.AreEqual(new[] { 1, 5 }, camelot.RequiredRuneCounts.ToArray());
    }

    [TestMethod]
    public void CreateReadModel_PreservesEveryLegacyTeleportValue()
    {
        var definitions = MagicTeleportCatalog.CreateReadModel(MagicTeleportDefinitionSeeder.CreateDefinitions())
            .ToDictionary(definition => (definition.SpellBook, definition.ButtonId));
        var expected = new (MagicBook Book, int Button, int X, int Y, int Z, int Distance, int Level, double Experience, string Runes, string Counts)[]
        {
            (MagicBook.StandardBook, 37, 2413, 2840, 0, 5, 10, 19, "563,555,556", "1,1,1"),
            (MagicBook.StandardBook, 40, 3213, 3428, 0, 5, 25, 35, "563,554,556", "1,1,3"),
            (MagicBook.StandardBook, 43, 3222, 3218, 0, 4, 31, 41, "563,557,556", "1,1,3"),
            (MagicBook.StandardBook, 46, 2965, 3380, 0, 4, 37, 48, "563,555,556", "1,1,3"),
            (MagicBook.StandardBook, 51, 2757, 3478, 0, 3, 45, 55.5, "563,556", "1,5"),
            (MagicBook.StandardBook, 57, 2662, 3307, 0, 6, 51, 61, "563,555", "2,2"),
            (MagicBook.StandardBook, 62, 2931, 4711, 0, 3, 58, 68, "563,557", "2,2"),
            (MagicBook.StandardBook, 69, 2891, 3678, 0, 3, 61, 71, "563,554", "2,2"),
            (MagicBook.AncientBook, 40, 3097, 9869, 0, 1, 54, 64, "563,554,556", "2,1,1"),
            (MagicBook.AncientBook, 41, 3308, 3332, 0, 1, 60, 70, "563,566", "2,1"),
            (MagicBook.AncientBook, 42, 3494, 3477, 0, 2, 66, 76, "563,565", "2,1"),
            (MagicBook.AncientBook, 43, 3003, 3470, 0, 2, 72, 82, "563,555", "2,4"),
            (MagicBook.AncientBook, 44, 2966, 3696, 0, 2, 78, 88, "563,554,556", "2,3,2"),
            (MagicBook.AncientBook, 45, 3185, 3664, 0, 3, 84, 94, "563,566", "2,2"),
            (MagicBook.AncientBook, 46, 3287, 3883, 0, 2, 90, 100, "563,565", "2,2"),
            (MagicBook.AncientBook, 47, 2972, 3873, 0, 2, 96, 106, "563,555", "2,8"),
            (MagicBook.LunarBook, 43, 2110, 3915, 0, 2, 69, 66, "9075,563,557", "2,1,2"),
            (MagicBook.LunarBook, 54, 2455, 3234, 0, 1, 71, 69, "9075,563,557", "2,1,6"),
            (MagicBook.LunarBook, 67, 3007, 3321, 0, 2, 72, 70, "9075,563,556", "2,1,2"),
            (MagicBook.LunarBook, 47, 2541, 3760, 0, 2, 72, 71, "9075,563,555", "2,1,1"),
            (MagicBook.LunarBook, 22, 2519, 3571, 0, 2, 75, 76, "9075,563,554", "2,2,3"),
            (MagicBook.LunarBook, 69, 2636, 3340, 0, 2, 76, 76, "9075,563,555", "2,1,5"),
            (MagicBook.LunarBook, 41, 2660, 3157, 0, 2, 78, 80, "9075,563,555", "2,2,4"),
            (MagicBook.LunarBook, 40, 2613, 3381, 0, 2, 85, 89, "9075,563,555", "3,3,8"),
            (MagicBook.LunarBook, 44, 2805, 3434, 0, 2, 87, 92, "9075,563,555", "3,3,10"),
            (MagicBook.LunarBook, 51, 2952, 3931, 0, 2, 89, 96, "9075,563,555", "3,3,8")
        };

        foreach (var row in expected)
        {
            var actual = definitions[(row.Book, row.Button)];
            Assert.AreEqual(row.X, actual.CoordX, $"{row.Book}/{row.Button} X");
            Assert.AreEqual(row.Y, actual.CoordY, $"{row.Book}/{row.Button} Y");
            Assert.AreEqual(row.Z, actual.CoordZ, $"{row.Book}/{row.Button} Z");
            Assert.AreEqual(row.Distance, actual.Distance, $"{row.Book}/{row.Button} distance");
            Assert.AreEqual(row.Level, actual.RequiredLevel, $"{row.Book}/{row.Button} level");
            Assert.AreEqual(row.Experience, actual.Experience, $"{row.Book}/{row.Button} experience");
            Assert.AreEqual(row.Runes, string.Join(',', actual.RequiredRunes.Select(rune => (int)rune)), $"{row.Book}/{row.Button} runes");
            Assert.AreEqual(row.Counts, string.Join(',', actual.RequiredRuneCounts), $"{row.Book}/{row.Button} rune counts");
        }
    }

    [TestMethod]
    public void CreateReadModel_RejectsDuplicateDefinitions()
    {
        var definitions = MagicTeleportDefinitionSeeder.CreateDefinitions();

        var duplicate = Assert.Throws<InvalidOperationException>(() => MagicTeleportCatalog.CreateReadModel(definitions.Append(definitions[0])));
        StringAssert.Contains(duplicate.Message, "Duplicate");
    }

    [TestMethod]
    public void CreateReadModel_RejectsReservedLunarButton()
    {
        var definitions = MagicTeleportDefinitionSeeder.CreateDefinitions();
        definitions.Single(definition => definition.SpellBook == SkillsMagicTeleportBook.StandartBook && definition.ButtonId == 37).SpellBook = SkillsMagicTeleportBook.LunarBook;

        var exception = Assert.Throws<InvalidOperationException>(() => MagicTeleportCatalog.CreateReadModel(definitions));

        StringAssert.Contains(exception.Message, "LunarBook");
        StringAssert.Contains(exception.Message, "37");
        StringAssert.Contains(exception.Message, "Vengeance");
    }

    [TestMethod]
    public void CreateReadModel_RejectsBooksNotDispatchedBySpellBookTab()
    {
        var definitions = MagicTeleportDefinitionSeeder.CreateDefinitions();
        definitions.Single(definition => definition.SpellBook == SkillsMagicTeleportBook.StandartBook && definition.ButtonId == 37).SpellBook = SkillsMagicTeleportBook.DungeoneeringBook;

        var exception = Assert.Throws<InvalidOperationException>(() => MagicTeleportCatalog.CreateReadModel(definitions));

        StringAssert.Contains(exception.Message, "DungeoneeringBook");
        StringAssert.Contains(exception.Message, "unsupported spellbook");
    }

    [TestMethod]
    [DataRow(SkillsMagicTeleportBook.StandartBook, (short)37, (ushort)0, (ushort)2840, (byte)0, (ushort)5, (byte)10, 19.0, "563,555,556", "1,1,1")]
    [DataRow(SkillsMagicTeleportBook.StandartBook, (short)37, (ushort)2413, (ushort)2840, (byte)4, (ushort)5, (byte)10, 19.0, "563,555,556", "1,1,1")]
    [DataRow(SkillsMagicTeleportBook.StandartBook, (short)37, (ushort)2413, (ushort)2840, (byte)0, (ushort)5, (byte)100, 19.0, "563,555,556", "1,1,1")]
    [DataRow(SkillsMagicTeleportBook.StandartBook, (short)37, (ushort)2413, (ushort)2840, (byte)0, (ushort)5, (byte)10, 19.0, "999999", "1")]
    [DataRow(SkillsMagicTeleportBook.StandartBook, (short)37, (ushort)2413, (ushort)2840, (byte)0, (ushort)5, (byte)10, 19.0, "563,555", "1")]
    [DataRow((SkillsMagicTeleportBook)0, (short)37, (ushort)2413, (ushort)2840, (byte)0, (ushort)5, (byte)10, 19.0, "563,555,556", "1,1,1")]
    public void CreateReadModel_RejectsInvalidDefinition(SkillsMagicTeleportBook book, short buttonId, ushort x, ushort y, byte z, ushort distance, byte level, double xp, string runes, string counts)
    {
        var definitions = MagicTeleportDefinitionSeeder.CreateDefinitions().ToList();
        var definition = definitions.Single(row => row.SpellBook == SkillsMagicTeleportBook.StandartBook && row.ButtonId == 37);
        definition.SpellBook = book;
        definition.ButtonId = buttonId;
        definition.CoordX = x;
        definition.CoordY = y;
        definition.CoordZ = z;
        definition.Distance = distance;
        definition.RequiredLevel = level;
        definition.Experience = (decimal)xp;
        definition.RequiredRunes = runes;
        definition.RequiredRunesCount = counts;

        Assert.Throws<InvalidOperationException>(() => MagicTeleportCatalog.CreateReadModel(definitions));
    }
}
