using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Services.GameWorld.Store;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class NpcStoreTests
{
    [TestMethod]
    public async Task FindByIndexAsync_UsesTheNpcIndex()
    {
        var store = new NpcStore();
        var firstNpc = Substitute.For<INpc>();
        var secondNpc = Substitute.For<INpc>();

        await store.AddAsync(firstNpc);
        await store.AddAsync(secondNpc);

        var actual = await store.FindByIndexAsync(secondNpc.Index);

        Assert.AreSame(secondNpc, actual);
    }

    [TestMethod]
    public async Task FindByIndexAsync_ReturnsNullForAnInvalidIndex()
    {
        var store = new NpcStore();

        var actual = await store.FindByIndexAsync(-1);

        Assert.IsNull(actual);
    }

    [TestMethod]
    public async Task AsyncOperations_WhenWriterLockIsHeldAndTokenIsCanceled_ThrowOperationCanceledException()
    {
        var store = new NpcStore();
        var existing = Substitute.For<INpc>();
        Assert.IsTrue(await store.AddAsync(existing));

        var enteredWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = Substitute.For<INpc>();
        blocker.When(npc => npc.Index = Arg.Any<int>()).Do(_ =>
        {
            enteredWriter.TrySetResult();
            releaseWriter.Task.GetAwaiter().GetResult();
        });

        await StoreLockContentionTestHelper.AssertCanceledWhileWriterLockIsHeldAsync(
            async () => await store.AddAsync(blocker),
            enteredWriter,
            releaseWriter,
            ct => store.CountAsync(ct).AsTask(),
            ct => store.FindByIndexAsync(existing.Index, ct).AsTask(),
            ct => store.AddAsync(Substitute.For<INpc>(), ct).AsTask(),
            ct => store.RemoveAsync(existing, ct).AsTask());
    }
}
