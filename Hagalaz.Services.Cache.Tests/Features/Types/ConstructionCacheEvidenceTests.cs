using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Logic.Codecs;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Abstractions.Types.Providers;
using Hagalaz.Cache.Extensions;
using Hagalaz.Cache.Types;
using Hagalaz.Services.Cache.Features.Widgets;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.Cache.Tests.Features.Types;

[TestClass]
[TestCategory("Revision742Cache")]
public sealed class ConstructionCacheEvidenceTests
{
    private static readonly (int Label, int Price, string Name, int Level, int Coins)[] RoomChoices =
    [
        (46, 68, "Parlour", 1, 1000),
        (47, 69, "Garden", 1, 1000),
        (48, 70, "Kitchen", 5, 5000),
        (49, 71, "Dining room", 10, 5000),
        (50, 72, "Workshop", 15, 10000),
        (51, 73, "Bedroom", 20, 10000),
        (52, 74, "Hall - Skill trophies", 25, 15000),
        (53, 75, "Games room", 30, 25000),
        (54, 76, "Combat room", 32, 25000),
        (55, 77, "Hall - Quest trophies", 35, 25000),
        (56, 78, "Menagerie", 37, 30000),
        (57, 79, "Study", 40, 50000),
        (58, 80, "Costume room", 42, 50000),
        (59, 81, "Chapel", 45, 50000),
        (60, 82, "Portal chamber", 50, 100000),
        (61, 83, "Formal garden", 55, 75000),
        (62, 84, "Throne room", 60, 150000),
        (63, 85, "Oubliette", 65, 150000),
        (64, 86, "Dungeon - Corridor", 70, 7500),
        (65, 87, "Dungeon - Junction", 70, 7500),
        (66, 89, "Dungeon - Stairs", 70, 7500),
        (88, 90, "Dungeon - Pit", 70, 10000),
        (91, 92, "Treasure room", 75, 250000),
    ];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ParlourRugBookcaseAndCurtainMarkersMatchTheirBuildableModels()
    {
        using var services = OpenPinnedCache();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var models = services.GetRequiredService<ICacheAPI>().ReadReferenceTable(7);
        var parlour = services.GetRequiredService<IMapProvider>().Get(7503).Objects
            .Where(o => o.X / 8 == 0 && o.Y / 8 == 7 && o.Z == 0).ToArray();
        foreach (var (marker, copies) in new[] { (15413, 4), (15414, 8), (15415, 4), (15416, 2), (15419, 8) })
        {
            Assert.HasCount(copies, parlour.Where(o => o.Id == marker));
            Assert.AreEqual("Build", objects.Get(marker).Actions[4]);
        }

        foreach (var id in Enumerable.Range(13588, 12))
        {
            var placed = (ObjectType)objects.Get(id);
            Assert.AreEqual("Remove", placed.Actions[4]);
            Assert.IsTrue(placed.ModelIDs.SelectMany(ids => ids).All(modelId => models.GetEntry(modelId) is not null));
        }

        foreach (var (preview, corner) in new[] { (8316, 13588), (8317, 13591), (8318, 13594) })
            CollectionAssert.Contains(((ObjectType)objects.Get(corner)).ModelIDs.SelectMany(ids => ids).ToArray(), items.Get(preview).InterfaceModelId);

        foreach (var (preview, placed, flatpack) in new[] { (8319, 13597, 8510), (8320, 13598, 8512), (8321, 13599, 8514) })
        {
            Assert.AreEqual("Search", objects.Get(placed).Actions[0]);
            Assert.AreEqual(items.Get(preview).Name, items.Get(flatpack).Name);
            Assert.AreEqual(-1, items.Get(flatpack).NoteTemplateId);
            Assert.AreEqual(flatpack, items.Get(flatpack + 1).NoteId);
        }
    }

    [TestMethod]
    public void HouseFireplacesHaveMatchingLightAndBurningModelsInAllThreeRooms()
    {
        using var services = OpenPinnedCache();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var maps = services.GetRequiredService<IMapProvider>();
        var landscape = maps.Get(7503).Objects;
        foreach (var (partX, partY, hotspot) in new[] { (0, 7, 15418), (4, 7, 15301), (6, 7, 15267) })
        {
            Assert.HasCount(1, landscape.Where(o => o.X / 8 == partX && o.Y / 8 == partY && o.Z == 0 && o.Id == hotspot));
            Assert.AreEqual("Build", objects.Get(hotspot).Actions[4]);
        }

        foreach (var (unlit, lit, animation) in new[] { (13609, 13610, 3105), (13611, 13612, 477), (13613, 13614, 477) })
        {
            var fireplace = objects.Get(unlit);
            var burning = objects.Get(lit);
            Assert.AreEqual("Light", fireplace.Actions[0]);
            Assert.AreEqual("Remove", fireplace.Actions[4]);
            Assert.AreEqual(fireplace.Name, burning.Name);
            CollectionAssert.Contains(((ObjectType)burning).AnimationIDs!, animation);
        }
    }

    [TestMethod]
    public void DiningBenchTiersHaveSeatActionsAndTheSeatedRenderSet()
    {
        using var services = OpenPinnedCache();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        foreach (var id in Enumerable.Range(13300, 7))
        {
            var seat = objects.Get(id);
            Assert.AreEqual("Sit-on", seat.Actions[0]);
            Assert.AreEqual("Remove", seat.Actions[4]);
            Assert.AreEqual(1, seat.SizeX);
            Assert.AreEqual(1, seat.SizeY);
        }

        const int seatedRender = 1489;
        var cache = services.GetRequiredService<ICacheAPI>();
        var member = cache.ReadReferenceTable(2).GetEntry(32)!.GetEntry(seatedRender)!;
        using var data = cache.Read(2, 32, member.Index);
        var render = services.GetRequiredService<ITypeCodec<IRenderAnimationType>>().Decode(seatedRender, data);
        Assert.AreEqual(11678, render.StandWalk?.Stand);
    }

    [TestMethod]
    public void RoomMenuHasTwentyThreeBuildChoicesAndExpectedCallbacks()
    {
        using var services = OpenPinnedCache();
        var cache = services.GetRequiredService<ICacheAPI>();
        var roomMenu = RealCacheCodecRoundTripTests.Members(cache, 3, 402).ToDictionary(member => member.Id, member => member.Bytes);
        var text = roomMenu.ToDictionary(member => member.Key, member => Encoding.Latin1.GetString(member.Value));
        Assert.HasCount(RoomChoices.Length, text.Values.Where(value => Regex.IsMatch(value, @": Lvl \d+")));

        foreach (var (index, choice) in RoomChoices.Index())
        {
            StringAssert.Contains(text[choice.Label], $"{choice.Name}: Lvl {choice.Level}");
            StringAssert.Contains(text[choice.Price], $"{choice.Coins.ToString(CultureInfo.InvariantCulture)} coins");
            StringAssert.Contains(text[93 + index], $"{choice.Name}\0");
            StringAssert.Contains(text[93 + index], "Build\0");
            TestContext.WriteLine($"room {choice.Label} {choice.Name}: level {choice.Level}, coins {choice.Coins}, build component {93 + index}");
        }

        AssertOpenCallback(roomMenu[117], 2686);
        var furnitureMenu = RealCacheCodecRoundTripTests.Members(cache, 3, 397).ToDictionary(member => member.Id, member => member.Bytes);
        AssertOpenCallback(furnitureMenu[0], 6315);
        AssertOpenCallback(furnitureMenu[1], 4260);
        AssertOpenCallback(furnitureMenu[25], 4261);
        AssertOpenCallback(furnitureMenu[27], 4262);
        var houseOptions = RealCacheCodecRoundTripTests.Members(cache, 3, 398).Single(member => member.Id == 15);
        AssertOpenCallback(houseOptions.Bytes, 2680);
    }

    [TestMethod]
    public void TemplateRegionsRetainDistinctBuildPlacementsAndModels()
    {
        using var services = OpenPinnedCache();
        var maps = services.GetRequiredService<IMapProvider>();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var models = services.GetRequiredService<ICacheAPI>().ReadReferenceTable(7);
        var objectTypes = new Dictionary<int, ObjectType>();
        var basePlacements = new List<IMapObject>();

        foreach (var (region, count) in new[] { (7503, 2953), (7759, 2216) })
        {
            var placements = new List<(IMapObject Placement, int BuildOption)>();
            foreach (var placement in maps.Get(region).Objects)
            {
                if (!objectTypes.TryGetValue(placement.Id, out var type))
                {
                    type = (ObjectType)objects.Get(placement.Id);
                    objectTypes.Add(placement.Id, type);
                }

                var buildOption = Array.IndexOf(type.Actions, "Build");
                if (buildOption >= 0 && buildOption < 5)
                    placements.Add((placement, buildOption + 1));
            }

            Assert.HasCount(count, placements, $"Build option coverage changed in region {region}.");
            Assert.HasCount(count, placements.Select(entry =>
                (entry.Placement.Id, entry.Placement.X, entry.Placement.Y, entry.Placement.Z,
                    entry.Placement.ShapeType, entry.Placement.Rotation)).Distinct());

            foreach (var group in placements.GroupBy(entry =>
                (X: (region >> 8) * 8 + entry.Placement.X / 8, Y: (region & 255) * 8 + entry.Placement.Y / 8, entry.Placement.Z))
                .OrderBy(group => group.Key))
            {
                var ids = string.Join(',', group.Select(entry => entry.Placement.Id).Distinct().Order());
                var options = string.Join(',', group.Select(entry => entry.BuildOption).Distinct().Order());
                TestContext.WriteLine($"source part {group.Key}: {group.Count()} build placements, option slots {options}, object IDs {ids}");
            }

            foreach (var id in placements.Select(entry => entry.Placement.Id).Distinct())
            {
                foreach (var model in objectTypes[id].ModelIDs.SelectMany(ids => ids))
                    Assert.IsNotNull(models.GetEntry(model), $"Hotspot {id} references missing model {model}.");
            }

            if (region == 7503)
                basePlacements.AddRange(placements.Select(entry => entry.Placement).Where(placement => placement.Z == 0));
        }

        Assert.HasCount(25, basePlacements.Select(placement => (placement.X / 8, placement.Y / 8)).Distinct());
        Assert.AreEqual(4, basePlacements.Count(placement => placement.Id == 15317 && placement.X / 8 == 4 && placement.Y / 8 == 3));
        Assert.AreEqual(8, basePlacements.Count(placement => placement.Id == 15317 && placement.X / 8 == 0 && placement.Y / 8 == 3));
        foreach (var (chunkX, chunkY, id) in new[] { (2, 3, 15380), (1, 6, 15380), (3, 6, 15381), (5, 6, 15390), (7, 6, 15391) })
        {
            Assert.IsTrue(basePlacements.Any(placement => placement.Id == id && placement.X / 8 == chunkX && placement.Y / 8 == chunkY),
                $"Expected stair anchor {id} in chunk ({chunkX}, {chunkY}).");
        }
    }

    private static void AssertOpenCallback(byte[] bytes, int scriptId)
    {
        var callbacks = WidgetCallbackDecoder.Decode(bytes);
        Assert.IsNotNull(callbacks);
        Assert.IsTrue(callbacks.Any(callback => callback.Event == "Open" && callback.ScriptId == scriptId), $"Expected open script {scriptId}.");
    }

    [TestMethod]
    public void FlatpackCategoriesAndWorkbenchTierEvidenceResolves()
    {
        using var services = OpenPinnedCache();
        var scripts = services.GetRequiredService<ITypeProvider<ICs2Definition>>();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var models = services.GetRequiredService<ICacheAPI>().ReadReferenceTable(7);

        // The script passes a category label and representative item to script 6316.
        const int callScript = 3;
        const int pushInt = 606;
        const int pushString = 145;
        var menu = scripts.Get(6315);
        var categories = Enumerable.Range(6, menu.Opcodes.Count - 6)
            .Where(index => menu.Opcodes[index] == callScript && menu.IntPool[index] == 6316)
            .Select(index => (Label: menu.StringPool[index - 6], Item: menu.IntPool[index - 5])).ToArray();
        Assert.HasCount(16, categories);
        Assert.HasCount(16, categories.Select(category => category.Label).Distinct());
        foreach (var (label, itemId) in categories)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(label));
            var item = items.Get(itemId);
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Name));
            Assert.IsNotNull(models.GetEntry(item.InterfaceModelId), $"No item model for {label} ({itemId}).");
            TestContext.WriteLine($"flatpack category {label}: representative item {itemId}");
        }

        var unlocks = scripts.Get(3);
        var benches = new[]
        {
            ("Wooden workbench", 17, 8375, "level 20 Construction"),
            ("Oak workbench", 32, 8376, "level 40 Construction"),
            ("Steel-framed workbench", 46, 8377, "level 60 Construction"),
            ("Workbench with vice", 62, 8378, "level 80 Construction"),
            ("Workbench with lathe", 77, 8379, "any level"),
        };

        foreach (var (label, level, item, cap) in benches)
        {
            var index = Enumerable.Range(2, unlocks.Opcodes.Count - 2).Single(index =>
                unlocks.Opcodes[index] == pushString && unlocks.StringPool[index] == label);
            Assert.AreEqual(pushInt, unlocks.Opcodes[index - 2]);
            Assert.AreEqual(pushInt, unlocks.Opcodes[index - 1]);
            Assert.AreEqual(level, unlocks.IntPool[index - 2]);
            Assert.AreEqual(item, unlocks.IntPool[index - 1]);
            Assert.IsTrue(unlocks.StringPool.Skip(index + 1).Take(14).Any(text => text?.Contains(cap, StringComparison.Ordinal) == true),
                $"Expected flatpack cap {cap} for {label}.");
        }

        Assert.IsTrue(unlocks.StringPool.Any(text => text?.Contains("dungeon (after Love Story)", StringComparison.Ordinal) == true));

        var limits = Enumerable.Range(2, unlocks.Opcodes.Count - 2)
            .Where(index => unlocks.Opcodes[index] == pushString && unlocks.Opcodes[index - 2] == pushInt)
            .Select(index => (Label: unlocks.StringPool[index], Level: unlocks.IntPool[index - 2]))
            .Where(entry => entry.Label?.StartsWith("Maximum ", StringComparison.Ordinal) == true)
            .ToDictionary(entry => entry.Label, entry => entry.Level);
        var plotLevels = new[] { 1, 15, 30, 45, 60 };
        foreach (var (index, level) in plotLevels.Index())
            Assert.AreEqual(level, limits[$"Maximum dimensions: {index + 3}x{index + 3}"]);

        var roomLevels = new[] { 1, 38, 44, 50, 56, 62, 68, 74, 80, 86, 92, 96, 99 };
        foreach (var (index, level) in roomLevels.Index())
            Assert.AreEqual(level, limits[$"Maximum rooms: {index + 20}"]);
    }

    [TestMethod]
    public void RecipePreviewModelsResolveEveryChairButRemainAmbiguousForOtherFurnishings()
    {
        using var services = OpenPinnedCache();
        var scripts = services.GetRequiredService<ITypeProvider<ICs2Definition>>();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var removableObjectsByModel = objects.GetAll().Cast<ObjectType>()
            .Where(type => Array.IndexOf(type.Actions, "Remove") is >= 0 and < 5)
            .SelectMany(type => type.ModelIDs.SelectMany(ids => ids).Select(model => (Model: model, Object: type.Id)))
            .ToLookup(entry => entry.Model, entry => entry.Object);

        // The furniture and general unlock section follows the rooms and precedes the plot and start-room guide entries.
        var unlocks = scripts.Get(3);
        var itemCount = items.ArchiveSize;
        var previews = Enumerable.Range(245, 5600 - 245)
            .Where(index => unlocks.Opcodes[index] == 145 && unlocks.Opcodes[index - 1] == 606 && unlocks.Opcodes[index - 2] == 606
                && unlocks.IntPool[index - 2] is >= 1 and <= 99 && unlocks.IntPool[index - 1] >= 0 && unlocks.IntPool[index - 1] < itemCount)
            .Select(index => (Item: unlocks.IntPool[index - 1], Level: unlocks.IntPool[index - 2]))
            .Select(preview => (preview.Item, preview.Level,
                Matches: removableObjectsByModel[items.Get(preview.Item).InterfaceModelId].Distinct().Order().ToArray()))
            .ToArray();

        Assert.HasCount(385, previews);
        Assert.AreEqual(81, previews.Count(preview => preview.Matches.Length == 0));
        Assert.AreEqual(220, previews.Count(preview => preview.Matches.Length == 1));
        Assert.AreEqual(84, previews.Count(preview => preview.Matches.Length > 1));
        var chairLevels = new[] { 1, 8, 14, 19, 26, 35, 50 };
        foreach (var (index, level) in chairLevels.Index())
        {
            var chair = previews.Single(preview => preview.Item == 8309 + index && preview.Level == level);
            CollectionAssert.AreEqual(new[] { 13581 + index }, chair.Matches);
        }

        foreach (var (id, name) in new[] { (960, "Plank"), (8778, "Oak plank"), (8780, "Teak plank"), (8782, "Mahogany plank") })
            Assert.IsTrue(string.Equals(name, items.Get(id).Name, StringComparison.OrdinalIgnoreCase), $"Expected {name} for item {id}.");

        var workbenchModels = new int[][]
        {
            [10557], [10556], [12188], [12188, 10559], [12188, 10559, 12186],
        };
        foreach (var (index, expectedModels) in workbenchModels.Index())
        {
            var id = 13704 + index;
            var bench = (ObjectType)objects.Get(id);
            CollectionAssert.AreEqual(expectedModels, bench.ModelIDs.SelectMany(models => models).ToArray());
            Assert.AreEqual("Work-at", bench.Actions[0]);
            Assert.AreEqual(index is 2 or 3, bench.Actions[3] == "Upgrade");
            Assert.AreEqual("Remove", bench.Actions[4]);
            CollectionAssert.Contains(previews.Single(preview => preview.Item == 8375 + index).Matches, id);
        }

        Assert.AreEqual("Build", ((ObjectType)objects.Get(15439)).Actions[4]);
        Assert.AreEqual("Build", ((ObjectType)objects.Get(15440)).Actions[4]);
        foreach (var item in new[] { 8377, 8378, 8379 })
            CollectionAssert.AreEqual(new[] { 13706, 13707, 13708, 52801 }, previews.Single(preview => preview.Item == item).Matches);
    }

    [TestMethod]
    public void KitchenBuildablesAndInventoryFlatpacksResolve()
    {
        using var services = OpenPinnedCache();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var guide = services.GetRequiredService<ITypeProvider<ICs2Definition>>().Get(3);
        (int Preview, int Placed, int Level)[] buildables =
        [
            (8216, 13528, 5), (8217, 13529, 11), (8218, 13531, 17), (8219, 13533, 24), (8220, 13536, 29),
            (8221, 13539, 34), (8222, 13542, 42), (8233, 13565, 9), (8234, 13566, 33), (8235, 13567, 43),
            (8236, 13574, 5), (8237, 13575, 19), (8238, 13576, 33), (8246, 13577, 12), (8247, 13578, 32), (8248, 13579, 52)
        ];
        foreach (var (preview, placed, level) in buildables)
        {
            Assert.IsTrue(Enumerable.Range(2, guide.Opcodes.Count - 2).Any(index =>
                guide.Opcodes[index] == 145 && guide.Opcodes[index - 2] == 606 && guide.Opcodes[index - 1] == 606 &&
                guide.IntPool[index - 2] == level && guide.IntPool[index - 1] == preview), $"Missing guide entry for {preview}.");
            Assert.AreEqual("Remove", ((ObjectType)objects.Get(placed)).Actions[4]);
        }

        var chairProducts = Enumerable.Range(0, 7).Select(offset => (Preview: 8309 + offset, Flatpack: 8496 + offset * 2));
        var tableProducts = Enumerable.Range(0, 3).Select(offset => (Preview: 8246 + offset, Flatpack: 8528 + offset * 2));
        foreach (var (previewId, flatpackId) in chairProducts.Concat(tableProducts))
        {
            var preview = items.Get(previewId);
            var flatpack = items.Get(flatpackId);
            Assert.AreEqual(preview.Name, flatpack.Name);
            Assert.AreNotEqual(preview.InterfaceModelId, flatpack.InterfaceModelId);
            Assert.AreEqual(flatpackId + 1, flatpack.NoteId);
            Assert.IsFalse(flatpack.Noted);
            Assert.IsTrue(items.Get(flatpackId + 1).Noted);
        }
    }

    [TestMethod]
    public void KitchenShelfPairsAndBarrelFlatpacksResolve()
    {
        using var services = OpenPinnedCache();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        for (var index = 0; index < 7; index++)
        {
            var utensilShelf = (ObjectType)objects.Get(13545 + index);
            var dishShelf = (ObjectType)objects.Get(13552 + index);
            var model = items.Get(8223 + index).InterfaceModelId;
            Assert.IsTrue(utensilShelf.ModelIDs.Concat(dishShelf.ModelIDs).SelectMany(models => models).Contains(model));
            Assert.AreEqual("Search", utensilShelf.Actions[0]);
            Assert.AreEqual("Search", dishShelf.Actions[0]);
            Assert.AreEqual("Remove", utensilShelf.Actions[4]);
            Assert.AreEqual("Remove", dishShelf.Actions[4]);
        }

        for (var index = 0; index < 6; index++)
        {
            var preview = items.Get(8239 + index);
            var flatpack = items.Get(8516 + index * 2);
            Assert.AreEqual(preview.Name, flatpack.Name);
            Assert.AreEqual(flatpack.Id + 1, flatpack.NoteId);
            Assert.IsFalse(flatpack.Noted);
            Assert.IsTrue(items.Get(flatpack.NoteId).Noted);
            Assert.AreEqual("Remove", ((ObjectType)objects.Get(13568 + index)).Actions[4]);
        }

        foreach (var (preview, placed) in new[] { (8230, 13559), (8231, 13561), (8232, 13563) })
        {
            var sink = (ObjectType)objects.Get(placed);
            Assert.AreEqual("Remove", sink.Actions[4]);
            CollectionAssert.Contains(sink.ModelIDs.SelectMany(models => models).ToArray(), items.Get(preview).InterfaceModelId);
        }
    }

    [TestMethod]
    public void KitchenSuppliesAndHouseDrinksResolve()
    {
        using var services = OpenPinnedCache();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        (int Id, string Name)[] supplies =
        [
            (7688, "Kettle"), (7690, "Full kettle"), (7702, "Teapot"), (7714, "Teapot"), (7726, "Teapot"),
            (7728, "Empty cup"), (7732, "Porcelain cup"), (7735, "Porcelain cup"), (7738, "Tea leaves"),
            (7742, "Beer glass"), (1887, "Cake tin"), (1923, "Bowl"), (2313, "Pie dish"), (1931, "Empty pot"), (1949, "Chef's hat"),
            (1927, "Bucket of milk"), (1944, "Egg"), (1933, "Pot of flour"), (1942, "Raw potato"),
            (1550, "Garlic"), (1957, "Onion"), (1985, "Cheese"),
        ];
        foreach (var (id, name) in supplies)
            Assert.AreEqual(name, items.Get(id).Name, ignoreCase: true, message: $"Unexpected item name for {id}.");

        foreach (var (houseDrink, ordinaryDrink) in new[] { (7740, 1917), (7752, 5763), (7744, 1905), (7746, 1909), (7748, 1911), (7754, 5755) })
        {
            Assert.AreEqual(items.Get(ordinaryDrink).Name, items.Get(houseDrink).Name);
            Assert.IsFalse(items.Get(houseDrink).Noted);
        }
    }

    [TestMethod]
    public void HouseTeaItemsExposeTheRecordedPreparationAndServingStates()
    {
        using var services = OpenPinnedCache();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        Assert.AreEqual("Hot kettle", items.Get(7691).Name);
        foreach (var full in new[] { 7692, 7704, 7716 })
        {
            for (var serving = 4; serving >= 1; serving--)
            {
                var pot = (ItemType)items.Get(full + (4 - serving) * 2);
                Assert.AreEqual($"Pot of tea ({serving})", pot.Name);
                CollectionAssert.Contains(pot.InventoryOptions, "Empty");
            }

            Assert.AreEqual("Teapot with leaves", items.Get(full + 8).Name);
            Assert.AreEqual("Teapot", items.Get(full + 10).Name);
        }

        foreach (var id in new[] { 7730, 7731, 7733, 7734, 7736, 7737 })
        {
            var cup = (ItemType)items.Get(id);
            Assert.AreEqual("Cup of tea", cup.Name);
            CollectionAssert.Contains(cup.InventoryOptions, "Drink");
            CollectionAssert.Contains(cup.InventoryOptions, "Empty");
        }
    }

    [TestMethod]
    public void DiningRoomProductsResolveToPlacedAssetsAndUnnotedFlatpacks()
    {
        using var services = OpenPinnedCache();
        var items = services.GetRequiredService<ITypeProvider<IItemType>>();
        var objects = services.GetRequiredService<ITypeProvider<IObjectType>>();
        var guide = services.GetRequiredService<ITypeProvider<ICs2Definition>>().Get(3);
        (int Preview, int Placed, int Flatpack, int[] Levels)[] groups =
        [
            (8115, 13293, 8548, [10, 22, 31, 38, 45, 52, 72]),
            (8108, 13300, 8562, [10, 22, 31, 38, 44, 52, 61])
        ];
        foreach (var (preview, placed, flatpack, levels) in groups)
        {
            foreach (var (index, level) in levels.Index())
            {
                var placedObject = (ObjectType)objects.Get(placed + index);
                var product = items.Get(flatpack + index * 2);
                Assert.AreEqual("Remove", placedObject.Actions[4]);
                Assert.IsTrue(Enumerable.Range(2, guide.Opcodes.Count - 2).Any(offset =>
                    guide.Opcodes[offset] == 145 && guide.Opcodes[offset - 2] == 606 && guide.Opcodes[offset - 1] == 606 &&
                    guide.IntPool[offset - 2] == level && guide.IntPool[offset - 1] == preview + index));
                Assert.AreEqual(product.Id + 1, product.NoteId);
                Assert.IsFalse(product.Noted);
                Assert.IsTrue(items.Get(product.NoteId).Noted);
                if (placedObject.Id == 13299)
                    Assert.AreEqual("Opulent table", placedObject.Name);
                else
                    CollectionAssert.Contains(placedObject.ModelIDs.SelectMany(models => models).ToArray(), items.Get(preview + index).InterfaceModelId);
            }
        }

        foreach (var placed in new[] { 13307, 13308, 13309, 13603, 13604, 13605, 13609, 13611, 13613 })
            Assert.AreEqual("Remove", ((ObjectType)objects.Get(placed)).Actions[4]);
    }

    private static ServiceProvider OpenPinnedCache()
    {
        var path = Environment.GetEnvironmentVariable("HAGALAZ_CONSTRUCTION_CACHE_742");
        if (string.IsNullOrWhiteSpace(path))
            Assert.Inconclusive("Set HAGALAZ_CONSTRUCTION_CACHE_742 to an extracted copy of the pinned 742 cache.");

        return new ServiceCollection().AddLogging().AddGameCache(options => options.Path = path).BuildServiceProvider();
    }
}
