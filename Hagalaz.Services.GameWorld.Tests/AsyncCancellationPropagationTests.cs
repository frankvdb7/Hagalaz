using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Mediator;
using Hagalaz.Services.GameWorld.Providers;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Store;
using MassTransit;
using MassTransit.Mediator;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class AsyncCancellationPropagationTests
{
    [TestMethod]
    public async Task GameSessionStore_WhenWriterLockIsHeldAndTokenIsCanceled_ThrowsOperationCanceledException()
    {
        var store = new GameSessionStore();
        var enteredWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWriter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocker = Substitute.For<IGameSession>();
        blocker.ConnectionId.Returns(_ =>
        {
            enteredWriter.TrySetResult();
            releaseWriter.Task.GetAwaiter().GetResult();
            return "blocker";
        });
        blocker.MasterId.Returns(1u);

        var holderTask = Task.Run(async () => await store.TryAdd(blocker));
        try
        {
            await enteredWriter.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cts = new CancellationTokenSource();
            var findAllTask = store.FindAll(cts.Token).AsTask();
            var findByMasterIdTask = store.FindByMasterId(1u, cts.Token).AsTask();
            var tryAddTask = store.TryAdd(Substitute.For<IGameSession>(), cts.Token).AsTask();

            cts.Cancel();

            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => findAllTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => findByMasterIdTask.WaitAsync(TimeSpan.FromSeconds(5)));
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => tryAddTask.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.IsFalse(holderTask.IsCompleted);
        }
        finally
        {
            releaseWriter.TrySetResult();
            await holderTask.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [TestMethod]
    public async Task MiningService_PropagatesCancellationTokenToQueriesAndGameObjectService()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var oreQuery = new TokenCapturingAsyncEnumerable<SkillsMiningOreDefinition>([]);
        var pickaxeQuery = new TokenCapturingAsyncEnumerable<SkillsMiningPickaxeDefinition>([]);
        var rockQuery = new TokenCapturingAsyncEnumerable<SkillsMiningRockDefinition>([]);

        var oreRepo = Substitute.For<IMiningOreRepository>();
        var pickaxeRepo = Substitute.For<IMiningPickaxeRepository>();
        var rockRepo = Substitute.For<IMiningRockRepository>();
        oreRepo.FindAll().Returns(oreQuery);
        pickaxeRepo.FindAll().Returns(pickaxeQuery);
        rockRepo.FindAll().Returns(rockQuery);

        var gameObjectService = Substitute.For<IGameObjectService>();
        var gameObjectDef = Substitute.For<IGameObjectDefinition>();
        gameObjectService.FindGameObjectDefinitionById(2090, token).Returns(Task.FromResult(gameObjectDef));
        var lootService = Substitute.For<ILootService>();

        var service = new MiningService(oreRepo, pickaxeRepo, rockRepo, gameObjectService, lootService);

        await service.FindAllOres(token);
        Assert.AreEqual(token, oreQuery.ObservedTokens[^1]);

        await service.FindOreByRockId(2090, token);
        Assert.AreEqual(token, oreQuery.ObservedTokens[^1]);

        await service.FindAllPickaxes(token);
        Assert.AreEqual(token, pickaxeQuery.ObservedTokens[^1]);

        await service.FindAllRocks(token);
        Assert.AreEqual(token, rockQuery.ObservedTokens[^1]);

        await service.FindRockById(2090, token);
        Assert.AreEqual(token, rockQuery.ObservedTokens[^1]);

        await service.FindRockLootById(2090, token);
        await gameObjectService.Received(1).FindGameObjectDefinitionById(2090, token);
    }

    [TestMethod]
    public async Task WoodcuttingService_PropagatesCancellationTokenToQueries()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var logQuery = new TokenCapturingAsyncEnumerable<SkillsWoodcuttingLogDefinition>([]);
        var treeQuery = new TokenCapturingAsyncEnumerable<SkillsWoodcuttingTreeDefinition>([]);
        var hatchetQuery = new TokenCapturingAsyncEnumerable<SkillsWoodcuttingHatchetDefinition>([]);

        var logRepo = Substitute.For<IWoodcuttingLogDefinitionRepository>();
        var treeRepo = Substitute.For<IWoodcuttingTreeDefinitionRepository>();
        var hatchetRepo = Substitute.For<IWoodcuttingHatchetDefinitionRepository>();
        logRepo.FindAll().Returns(logQuery);
        treeRepo.FindAll().Returns(treeQuery);
        hatchetRepo.FindAll().Returns(hatchetQuery);

        var service = new WoodcuttingService(hatchetRepo, treeRepo, logRepo);

        await service.FindAllLogs(token);
        Assert.AreEqual(token, logQuery.ObservedTokens[^1]);

        await service.FindLogByTreeId(1276, token);
        Assert.AreEqual(token, treeQuery.ObservedTokens[^1]);

        await service.FindTreeById(1276, token);
        Assert.AreEqual(token, treeQuery.ObservedTokens[^1]);

        await service.FindAllHatchets(token);
        Assert.AreEqual(token, hatchetQuery.ObservedTokens[^1]);
    }

    [TestMethod]
    public async Task StartupDefinitionStores_LoadAsync_PropagateCancellationTokenToQueries()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;

        var equipmentQuery = new TokenCapturingAsyncEnumerable<Hagalaz.Data.Entities.EquipmentDefinition>([]);
        var itemQuery = new TokenCapturingAsyncEnumerable<Hagalaz.Data.Entities.ItemDefinition>([]);
        var npcQuery = new TokenCapturingAsyncEnumerable<Hagalaz.Data.Entities.NpcDefinition>([]);
        var npcStatsQuery = new TokenCapturingAsyncEnumerable<Hagalaz.Data.Entities.NpcStatistic>([]);
        var npcBonusesQuery = new TokenCapturingAsyncEnumerable<Hagalaz.Data.Entities.NpcBonuses>([]);

        var equipmentRepo = Substitute.For<IEquipmentDefinitionRepository>();
        var itemRepo = Substitute.For<IItemDefinitionRepository>();
        var npcRepo = Substitute.For<INpcDefinitionRepository>();
        var npcStatsRepo = Substitute.For<INpcStatisticsRepository>();
        var npcBonusesRepo = Substitute.For<INpcBonusesRepository>();
        equipmentRepo.FindAll().Returns(equipmentQuery);
        itemRepo.FindAll().Returns(itemQuery);
        npcRepo.FindAll().Returns(npcQuery);
        npcStatsRepo.FindAll().Returns(npcStatsQuery);
        npcBonusesRepo.FindAll().Returns(npcBonusesQuery);

        await using var provider = new ServiceCollection()
            .AddSingleton(equipmentRepo)
            .AddSingleton(itemRepo)
            .AddSingleton(npcRepo)
            .AddSingleton(npcStatsRepo)
            .AddSingleton(npcBonusesRepo)
            .BuildServiceProvider();

        await new EquipmentStore(provider, Substitute.For<IRangedEquipmentCatalog>()).LoadAsync(token);
        await new ItemStore(provider, Substitute.For<ITypeProvider<IItemType>>(), NullLogger<ItemStore>.Instance).LoadAsync(token);
        await new NpcDefinitionStore(provider, Substitute.For<ITypeProvider<INpcType>>(), NullLogger<NpcDefinitionStore>.Instance).LoadAsync(token);

        CollectionAssert.AreEqual(new[] { token }, equipmentQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, itemQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, npcQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, npcStatsQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, npcBonusesQuery.ObservedTokens);
    }

    [TestMethod]
    public async Task GameMediator_GetResponseAsync_PropagatesCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var client = Substitute.For<IRequestClient<TestRequest>>();
        var response = Substitute.For<Response<TestResponse>>();
        var expected = new TestResponse();
        response.Message.Returns(expected);
        client.GetResponse<TestResponse>(Arg.Any<TestRequest>(), token, Arg.Any<RequestTimeout>())
            .Returns(Task.FromResult(response));

        var inner = Substitute.For<IMediator>();
        inner.CreateRequestClient<TestRequest>(default).Returns(client);
        var mediator = new GameMediator(inner, NullLogger<GameMediator>.Instance);

        var actual = await mediator.GetResponseAsync<TestRequest, TestResponse>(new TestRequest(), token);

        Assert.AreSame(expected, actual);
        await client.Received(1).GetResponse<TestResponse>(Arg.Any<TestRequest>(), token, Arg.Any<RequestTimeout>());
    }

    [TestMethod]
    public async Task CharacterService_AddAsync_PropagatesCancellationAndKeepsRollbackNonCanceled()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var character = Substitute.For<ICharacter>();
        var store = Substitute.For<ICharacterStore>();
        var entityStore = Substitute.For<IEntityStore>();
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
        store.AddAsync(character, token).Returns(ValueTask.FromResult(true));
        store.RemoveAsync(character, Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested))
            .Returns(ValueTask.FromResult(true));
#pragma warning restore CA2012
        entityStore.When(s => s.Add(character)).Do(_ => throw new InvalidOperationException("entity failed"));

        var service = new CharacterService(store, entityStore);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.AddAsync(character, token).AsTask());

        await store.Received(1).AddAsync(character, token);
        await store.Received(1).RemoveAsync(character, Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested));
    }

    [TestMethod]
    public async Task NpcService_RegisterAsync_PropagatesCancellationAndKeepsRollbackNonCanceled()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var npc = Substitute.For<INpc>();
        var store = Substitute.For<INpcStore>();
        var entityStore = Substitute.For<IEntityStore>();
#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
        store.AddAsync(npc, token).Returns(ValueTask.FromResult(true));
        store.RemoveAsync(npc, Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested))
            .Returns(ValueTask.FromResult(true));
#pragma warning restore CA2012
        entityStore.When(s => s.Add(npc)).Do(_ => throw new InvalidOperationException("entity failed"));

        var service = new NpcService(
            store,
            entityStore,
            new NpcDefinitionStore(Substitute.For<IServiceProvider>(), Substitute.For<ITypeProvider<INpcType>>(), NullLogger<NpcDefinitionStore>.Instance),
            Substitute.For<ITypeProvider<INpcDefinition>>(),
            NullLogger<NpcService>.Instance);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.RegisterAsync(npc, token));

        await store.Received(1).AddAsync(npc, token);
        await store.Received(1).RemoveAsync(npc, Arg.Is<CancellationToken>(ct => !ct.IsCancellationRequested));
    }

    [TestMethod]
    public async Task ScriptProviders_LoadAsync_PropagateCancellationTokenToFactories()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var observed = new List<CancellationToken>();

        await using var provider = new ServiceCollection()
            .AddSingleton<IGameObjectScriptFactory>(new CancelingGameObjectScriptFactory(observed))
            .AddSingleton<IItemScriptFactory>(new CancelingItemScriptFactory(observed))
            .AddSingleton<IFamiliarScriptFactory>(new CancelingFamiliarScriptFactory(observed))
            .BuildServiceProvider();

        var objectProvider = new GameObjectScriptProvider(provider, NullLogger<GameObjectScriptProvider>.Instance, Substitute.For<IDefaultGameObjectScriptProvider>());
        var itemProvider = new ItemScriptProvider(provider, Substitute.For<IDefaultItemScriptProvider>(), NullLogger<ItemScriptProvider>.Instance);
        var familiarProvider = new FamiliarScriptProvider(provider, Substitute.For<IDefaultFamiliarScriptProvider>(), NullLogger<FamiliarScriptProvider>.Instance);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => objectProvider.LoadAsync(cts.Token));
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => itemProvider.LoadAsync(cts.Token));
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => familiarProvider.LoadAsync(cts.Token));

        Assert.AreEqual(3, observed.Count);
        foreach (var token in observed)
        {
            Assert.AreEqual(cts.Token, token);
        }
    }

    public sealed class TestRequest;
    public sealed class TestResponse;

    private sealed class CancelingGameObjectScriptFactory(List<CancellationToken> observed) : IGameObjectScriptFactory
    {
        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            observed.Add(cancellationToken);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }
    }

    private sealed class CancelingItemScriptFactory(List<CancellationToken> observed) : IItemScriptFactory
    {
        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            observed.Add(cancellationToken);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }
    }

    private sealed class CancelingFamiliarScriptFactory(List<CancellationToken> observed) : IFamiliarScriptFactory
    {
        public async IAsyncEnumerable<(int npcId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            observed.Add(cancellationToken);
            await Task.Yield();
            cancellationToken.ThrowIfCancellationRequested();
            yield break;
        }
    }

    private sealed class TokenCapturingAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        private readonly TokenCapturingAsyncQueryProvider<T> _provider;

        public List<CancellationToken> ObservedTokens { get; } = [];

        public TokenCapturingAsyncEnumerable(IEnumerable<T> items) : base(items) =>
            _provider = new TokenCapturingAsyncQueryProvider<T>(this, ObservedTokens);

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            ObservedTokens.Add(cancellationToken);
            return new AsyncEnumerator(this.AsEnumerable().GetEnumerator(), cancellationToken);
        }

        IQueryProvider IQueryable.Provider => _provider;

        private sealed class AsyncEnumerator(IEnumerator<T> inner, CancellationToken token) : IAsyncEnumerator<T>
        {
            public T Current => inner.Current;

            public ValueTask<bool> MoveNextAsync()
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(inner.MoveNext());
            }

            public ValueTask DisposeAsync()
            {
                inner.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class TokenCapturingAsyncQueryProvider<T>(IQueryProvider inner, List<CancellationToken> observedTokens) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => inner.CreateQuery(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
            new TokenCapturingQueryable<TElement>(inner.CreateQuery<TElement>(expression), this, observedTokens);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            observedTokens.Add(cancellationToken);
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var executionResult = typeof(IQueryProvider)
                .GetMethods()
                .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod && m.GetParameters().Length == 1)
                .MakeGenericMethod(expectedResultType)
                .Invoke(inner, [expression]);

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class TokenCapturingQueryable<TElement>(
        IQueryable<TElement> inner,
        IAsyncQueryProvider provider,
        List<CancellationToken> observedTokens) : IQueryable<TElement>, IAsyncEnumerable<TElement>
    {
        public Type ElementType => inner.ElementType;
        public Expression Expression => inner.Expression;
        public IQueryProvider Provider => provider;
        public IEnumerator<TElement> GetEnumerator() => inner.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public IAsyncEnumerator<TElement> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            observedTokens.Add(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new AsyncEnumerator(inner.GetEnumerator(), cancellationToken);
        }

        private sealed class AsyncEnumerator(IEnumerator<TElement> inner, CancellationToken token) : IAsyncEnumerator<TElement>
        {
            public TElement Current => inner.Current;
            public ValueTask<bool> MoveNextAsync()
            {
                token.ThrowIfCancellationRequested();
                return ValueTask.FromResult(inner.MoveNext());
            }
            public ValueTask DisposeAsync()
            {
                inner.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
