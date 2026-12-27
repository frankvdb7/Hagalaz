using Hagalaz.Services.GameWorld.Configuration.Model;
using Hagalaz.Services.GameWorld.Store;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterStoreTests
{
    [TestMethod]
    public async Task AddAsync_RejectsDuplicateMasterId()
    {
        var store = new CharacterStore(Options.Create(new GameServerOptions
        {
            ClientRevision = 1,
            ClientRevisionPatch = 0,
            AuthenticationToken = "test"
        }));
        var first = Substitute.For<ICharacter>();
        var second = Substitute.For<ICharacter>();
        first.MasterId.Returns(42u);
        second.MasterId.Returns(42u);

        Assert.IsTrue(await store.AddAsync(first));
        Assert.IsFalse(await store.AddAsync(second));
        Assert.AreEqual(1, await store.CountAsync());
    }

    [TestMethod]
    public async Task FindByIdAsyncAndFindByIndexAsync_ReturnExactCharacters()
    {
        var store = CreateStore();
        var first = Substitute.For<ICharacter>();
        var second = Substitute.For<ICharacter>();
        first.MasterId.Returns(42u);
        first.Index.Returns(3);
        second.MasterId.Returns(43u);
        second.Index.Returns(4);

        Assert.IsTrue(await store.AddAsync(first));
        Assert.IsTrue(await store.AddAsync(second));

        Assert.AreSame(first, await store.FindByIdAsync(42));
        Assert.AreSame(second, await store.FindByIndexAsync(second.Index));
        Assert.IsNull(await store.FindByIdAsync(99));
        Assert.IsNull(await store.FindByIndexAsync(-1));
        Assert.IsNull(await store.FindByIndexAsync(int.MaxValue));
    }

    [TestMethod]
    public async Task AsyncOperations_WhenWriterLockIsHeldAndTokenIsCanceled_ThrowOperationCanceledException()
    {
        var store = CreateStore();
        var existing = Substitute.For<ICharacter>();
        existing.MasterId.Returns(1u);
        existing.Index.Returns(1);
        Assert.IsTrue(await store.AddAsync(existing));

        var enteredWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = Substitute.For<ICharacter>();
        blocker.MasterId.Returns(_ =>
        {
            enteredWriter.TrySetResult();
            releaseWriter.Task.GetAwaiter().GetResult();
            return 2u;
        });

        var holderTask = Task.Run(async () => await store.AddAsync(blocker));
        try
        {
            await enteredWriter.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cts = new CancellationTokenSource();
            var countTask = store.CountAsync(cts.Token).AsTask();
            var findByIdTask = store.FindByIdAsync(1u, cts.Token).AsTask();
            var findByIndexTask = store.FindByIndexAsync(1, cts.Token).AsTask();
            var addTask = store.AddAsync(Substitute.For<ICharacter>(), cts.Token).AsTask();
            var removeTask = store.RemoveAsync(existing, cts.Token).AsTask();

            cts.Cancel();

            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => countTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => findByIdTask.WaitAsync(TimeSpan.FromSeconds(5)));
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

    private static CharacterStore CreateStore() => new(Options.Create(new GameServerOptions
    {
        ClientRevision = 1,
        ClientRevisionPatch = 0,
        AuthenticationToken = "test"
    }));
}
