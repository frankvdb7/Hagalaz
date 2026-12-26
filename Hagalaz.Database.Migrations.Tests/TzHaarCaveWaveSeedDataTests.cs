using Hagalaz.Database.Migrations.Seeding;

namespace Hagalaz.Database.Migrations.Tests;

[TestClass]
public sealed class TzHaarCaveWaveSeedDataTests
{
    private static readonly HashSet<ushort> ValidFightCaveNpcIds =
    [
        2734, 2735, // Tz-Kih
        2736, 2737, // Tz-Kek
        2739, 2740, // Tok-Xil
        2741, 2742, // Yt-MejKot
        2743, 2744, // Ket-Zek
        2745        // TzTok-Jad
    ];

    [TestMethod]
    public void CreateWaveDefinitions_ProducesAll63ContiguousValidWaves()
    {
        var rows = TzHaarCaveWaveSeeder.CreateWaveDefinitions();

        var waveIds = rows.Select(r => r.WaveId).Distinct().Order().ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(1, 63).Select(i => (uint)i).ToArray(), waveIds);

        Assert.IsTrue(rows.All(r => ValidFightCaveNpcIds.Contains(r.NpcId)));
        Assert.IsTrue(rows.All(r => r.Count > 0));

        var duplicateKeys = rows.GroupBy(r => (r.WaveId, r.NpcId)).Where(g => g.Count() > 1).ToList();
        Assert.IsEmpty(duplicateKeys);
    }

    [TestMethod]
    [DataRow(1, new[] { 2734 })]
    [DataRow(2, new[] { 2734, 2735 })]
    [DataRow(3, new[] { 2736 })]
    [DataRow(6, new[] { 2736, 2737 })]
    [DataRow(7, new[] { 2739 })]
    [DataRow(14, new[] { 2739, 2740 })]
    [DataRow(15, new[] { 2741 })]
    [DataRow(30, new[] { 2741, 2742 })]
    [DataRow(31, new[] { 2743 })]
    [DataRow(61, new[] { 2741, 2742, 2743 })]
    [DataRow(62, new[] { 2743, 2744 })]
    [DataRow(63, new[] { 2745 })]
    public void CreateWaveDefinitions_MatchesCanonicalWaveComposition(int waveId, int[] expectedNpcIds)
    {
        var waveRows = TzHaarCaveWaveSeeder.CreateWaveDefinitions()
            .Where(row => row.WaveId == (uint)waveId)
            .OrderBy(row => row.NpcId)
            .ToArray();

        Assert.IsTrue(waveRows.All(row => row.Count == 1));
        CollectionAssert.AreEqual(expectedNpcIds, waveRows.Select(row => (int)row.NpcId).ToArray());
    }
}
