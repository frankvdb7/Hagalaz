using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Services;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class TzHaarCaveServiceTests
{
    [TestMethod]
    public void BuildWaveDefinitions_GroupsMultiNpcRowsAndOrdersAscending()
    {
        var rows = new[]
        {
            new MinigamesTzhaarCaveWave { WaveId = 62, NpcId = 2744, Count = 1 },
            new MinigamesTzhaarCaveWave { WaveId = 2, NpcId = 2735, Count = 1 },
            new MinigamesTzhaarCaveWave { WaveId = 62, NpcId = 2743, Count = 1 },
            new MinigamesTzhaarCaveWave { WaveId = 2, NpcId = 2734, Count = 1 }
        };

        var waves = TzHaarCaveService.BuildWaveDefinitions(rows);

        Assert.HasCount(2, waves);
        Assert.AreEqual(2, waves[0].WaveId);
        CollectionAssert.AreEqual(new[] { new WaveDto.NpcWaveDto(2734, 1), new WaveDto.NpcWaveDto(2735, 1) }, waves[0].Npcs.ToArray());
        Assert.AreEqual(62, waves[1].WaveId);
        CollectionAssert.AreEqual(new[] { new WaveDto.NpcWaveDto(2743, 1), new WaveDto.NpcWaveDto(2744, 1) }, waves[1].Npcs.ToArray());
    }

    [TestMethod]
    [DataRow((uint)0, (ushort)2734, 1)]
    [DataRow((uint)1, (ushort)0, 1)]
    [DataRow((uint)1, (ushort)2734, 0)]
    [DataRow((uint)1, (ushort)2734, -2)]
    public void BuildWaveDefinitions_RejectsInvalidRows(uint waveId, ushort npcId, int count)
    {
        var rows = new[] { new MinigamesTzhaarCaveWave { WaveId = waveId, NpcId = npcId, Count = count } };

        Assert.ThrowsExactly<InvalidOperationException>(() => TzHaarCaveService.BuildWaveDefinitions(rows));
    }
}
