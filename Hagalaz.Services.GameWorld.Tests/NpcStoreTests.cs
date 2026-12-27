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

        var holderTask = Task.Run(async () => await store.AddAsync(blocker));
        try
        {
            await enteredWriter.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cts = new CancellationTokenSource();
            var countTask = store.CountAsync(cts.Token).AsTask();
            var findByIndexTask = store.FindByIndexAsync(existing.Index, cts.Token).AsTask();
            var addTask = store.AddAsync(Substitute.For<INpc>(), cts.Token).AsTask();
            var removeTask = store.RemoveAsync(existing, cts.Token).AsTask();

            cts.Cancel();

            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => countTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => findByIndexTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => addTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => removeTask.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.IsFalse(holderTask.IsCompleted);
        }
        finally
        {
            releaseWriter.TrySetResult();
            await holderTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
