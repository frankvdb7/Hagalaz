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
    public void CreateWaveDefinitions_MatchesCanonicalWaveCompositions()
    {
        var byWave = TzHaarCaveWaveSeeder.CreateWaveDefinitions()
            .GroupBy(r => (int)r.WaveId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(r => r.NpcId).Select(r => (NpcId: (int)r.NpcId, r.Count)).ToArray());

        CollectionAssert.AreEqual(new[] { (2734, 1) }, byWave[1]);
        CollectionAssert.AreEqual(new[] { (2734, 1), (2735, 1) }, byWave[2]);
        CollectionAssert.AreEqual(new[] { (2736, 1) }, byWave[3]);
        CollectionAssert.AreEqual(new[] { (2736, 1), (2737, 1) }, byWave[6]);
        CollectionAssert.AreEqual(new[] { (2739, 1) }, byWave[7]);
        CollectionAssert.AreEqual(new[] { (2739, 1), (2740, 1) }, byWave[14]);
        CollectionAssert.AreEqual(new[] { (2741, 1) }, byWave[15]);
        CollectionAssert.AreEqual(new[] { (2741, 1), (2742, 1) }, byWave[30]);
        CollectionAssert.AreEqual(new[] { (2743, 1) }, byWave[31]);
        CollectionAssert.AreEqual(new[] { (2741, 1), (2742, 1), (2743, 1) }, byWave[61]);
        CollectionAssert.AreEqual(new[] { (2743, 1), (2744, 1) }, byWave[62]);
        CollectionAssert.AreEqual(new[] { (2745, 1) }, byWave[63]);
    }
}
