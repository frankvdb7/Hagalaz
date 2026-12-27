#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using System.Linq.Expressions;
using Hagalaz.Authorization.Messages;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Authorization.Consumers;
using Hagalaz.Services.Authorization.Data;
using Hagalaz.Services.Authorization.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;

namespace Hagalaz.Services.Authorization.Tests;

[TestClass]
public sealed class AsyncCancellationPropagationTests
{
    [TestMethod]
    public async Task OffenceService_HasActiveBanOffenceAsync_PropagatesCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var offencesQuery = new TokenCapturingAsyncEnumerable<CharactersOffence>([]);
        var unitOfWork = Substitute.For<ICharacterUnitOfWork>();
        var repo = Substitute.For<ICharacterOffenceRepository>();
        repo.FindOffenceByMasterId(42u).Returns(offencesQuery);
        unitOfWork.CharacterOffenceRepository.Returns(repo);

        var service = new OffenceService(unitOfWork);

        Assert.IsFalse(await service.HasActiveBanOffenceAsync(42u, token));
        CollectionAssert.AreEqual(new[] { token }, offencesQuery.ObservedTokens);

        cts.Cancel();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.HasActiveBanOffenceAsync(42u, cts.Token).AsTask());
    }

    [TestMethod]
    public async Task GetTokensRequestConsumer_Consume_PropagatesCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var application = new OpenIddictEntityFrameworkCoreApplication { Id = "app-id" };

        var applicationManager = Substitute.For<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>(
            Substitute.For<IOpenIddictApplicationCache<OpenIddictEntityFrameworkCoreApplication>>(),
            NullLogger<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictApplicationStore<OpenIddictEntityFrameworkCoreApplication>>());
        applicationManager.FindByClientIdAsync("world-client", token)
            .Returns(_ => new ValueTask<OpenIddictEntityFrameworkCoreApplication?>(application));
        applicationManager.GetIdAsync(application, token)
            .Returns(_ => new ValueTask<string?>("app-id"));

        var tokensStream = new TokenCapturingAsyncStream<OpenIddictEntityFrameworkCoreToken>([]);
        var tokenManager = Substitute.For<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>(
            Substitute.For<IOpenIddictTokenCache<OpenIddictEntityFrameworkCoreToken>>(),
            NullLogger<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictTokenStore<OpenIddictEntityFrameworkCoreToken>>());
        tokenManager.FindAsync("42", "app-id", "valid", null, token)
            .Returns(tokensStream);

        var context = Substitute.For<ConsumeContext<GetTokensRequestMessage>>();
        context.Message.Returns(new GetTokensRequestMessage("world-client", "42") { Status = "valid" });
        context.CancellationToken.Returns(token);
        GetTokensResponseMessage? response = null;
        context.RespondAsync(Arg.Any<GetTokensResponseMessage>())
            .Returns(callInfo =>
            {
                response = callInfo.Arg<GetTokensResponseMessage>();
                return Task.CompletedTask;
            });

        await new GetTokensRequestConsumer(tokenManager, applicationManager).Consume(context);

        Assert.IsNotNull(response);
        Assert.IsEmpty(response.Tokens);
        await applicationManager.Received(1).FindByClientIdAsync("world-client", token);
        await applicationManager.Received(1).GetIdAsync(application, token);
        tokenManager.Received(1).FindAsync("42", "app-id", "valid", null, token);
        CollectionAssert.AreEqual(new[] { token }, tokensStream.ObservedTokens);
    }

    private sealed class TokenCapturingAsyncStream<T>(IEnumerable<T> items) : IAsyncEnumerable<T>
    {
        public List<CancellationToken> ObservedTokens { get; } = [];

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            ObservedTokens.Add(cancellationToken);
            return new AsyncEnumerator(items.GetEnumerator(), cancellationToken);
        }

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

    private sealed class TokenCapturingAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        private readonly TokenCapturingAsyncQueryProvider _provider;

        public List<CancellationToken> ObservedTokens { get; } = [];

        public TokenCapturingAsyncEnumerable(IEnumerable<T> items) : base(items) =>
            _provider = new TokenCapturingAsyncQueryProvider(this, ObservedTokens);

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            ObservedTokens.Add(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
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

    private sealed class TokenCapturingAsyncQueryProvider(IQueryProvider inner, List<CancellationToken> observedTokens) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => inner.CreateQuery(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => inner.CreateQuery<TElement>(expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            observedTokens.Add(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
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
}
#pragma warning restore CA2012
