#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using System.Linq.Expressions;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Contacts.Data;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Services.Contacts.Store;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.Contacts.Tests;

[TestClass]
public sealed class ContactServiceCancellationTests
{
    [TestMethod]
    public async Task AddContactAsync_WhenCommitCanceled_RollsBackAndThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var unitOfWork = Substitute.For<ICharacterUnitOfWork>();
        var contactsRepo = Substitute.For<ICharacterContactsRepository>();
        unitOfWork.CharacterContactsRepository.Returns(contactsRepo);
        unitOfWork.CommitAsync(token).Returns<ValueTask>(_ => throw new OperationCanceledException(token));
        unitOfWork.RollbackAsync().Returns(ValueTask.CompletedTask);

        var service = new ContactService(unitOfWork, new ContactSessionStore(), NullLogger<ContactService>.Instance);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.AddContactAsync(1u, 2u, ignore: false, token).AsTask());

        await unitOfWork.Received(1).CommitAsync(token);
        await unitOfWork.Received(1).RollbackAsync();
    }

    [TestMethod]
    public async Task RemoveContactAsync_WhenCommitCanceled_RollsBackAndThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var existingContact = new CharactersContact { MasterId = 1u, ContactId = 2u };
        var contactQuery = new TokenCapturingAsyncEnumerable<CharactersContact>([existingContact]);

        var unitOfWork = Substitute.For<ICharacterUnitOfWork>();
        var contactsRepo = Substitute.For<ICharacterContactsRepository>();
        contactsRepo.FindContactByIdAsync(1u, 2u).Returns(contactQuery);
        unitOfWork.CharacterContactsRepository.Returns(contactsRepo);
        unitOfWork.CommitAsync(token).Returns<ValueTask>(_ => throw new OperationCanceledException(token));
        unitOfWork.RollbackAsync().Returns(ValueTask.CompletedTask);

        var service = new ContactService(unitOfWork, new ContactSessionStore(), NullLogger<ContactService>.Instance);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.RemoveContactAsync(1u, 2u, token).AsTask());

        CollectionAssert.AreEqual(new[] { token }, contactQuery.ObservedTokens);
        await unitOfWork.Received(1).CommitAsync(token);
        await unitOfWork.Received(1).RollbackAsync();
    }

    [TestMethod]
    public async Task SetContactSettingsAsync_WhenCommitCanceled_RollsBackAndThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var profile = new CharactersProfile { MasterId = 1u, Data = "{}" };
        var profileQuery = new TokenCapturingAsyncEnumerable<CharactersProfile>([profile]);

        var unitOfWork = Substitute.For<ICharacterUnitOfWork>();
        var profilesRepo = Substitute.For<ICharacterProfilesRepository>();
        profilesRepo.FindById(1u).Returns(profileQuery);
        unitOfWork.CharacterProfilesRepository.Returns(profilesRepo);
        unitOfWork.CommitAsync(token).Returns<ValueTask>(_ => throw new OperationCanceledException(token));
        unitOfWork.RollbackAsync().Returns(ValueTask.CompletedTask);

        var service = new ContactService(unitOfWork, new ContactSessionStore(), NullLogger<ContactService>.Instance);
        var settings = new ContactSettingsDto
        {
            Availability = new ContactSettingsDto.AvailabilitySettingsDto
            {
                Everyone = true,
                Friends = false,
                Off = false
            }
        };

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.SetContactSettingsAsync(1u, settings, token).AsTask());

        CollectionAssert.AreEqual(new[] { token }, profileQuery.ObservedTokens);
        await unitOfWork.Received(1).CommitAsync(token);
        await unitOfWork.Received(1).RollbackAsync();
    }

    [TestMethod]
    public async Task FindFriendsByIdAsync_PropagatesCancellationThroughMapContactsAsync()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var friend = new CharactersContact
        {
            MasterId = 1u,
            ContactId = 2u,
            FcRank = 0,
            Contact = new Character { Id = 2u, DisplayName = "Alice", PreviousDisplayName = null }
        };
        var friendsQuery = new TokenCapturingAsyncEnumerable<CharactersContact>([friend]);
        var mutualQuery = new TokenCapturingAsyncEnumerable<CharactersContact>([]);
        var profileQuery = new TokenCapturingAsyncEnumerable<CharactersProfile>([]);

        var unitOfWork = Substitute.For<ICharacterUnitOfWork>();
        var contactsRepo = Substitute.For<ICharacterContactsRepository>();
        var profilesRepo = Substitute.For<ICharacterProfilesRepository>();
        contactsRepo.FindFriendsByMasterId(1u).Returns(friendsQuery);
        contactsRepo.FindFriendsByMasterId(2u).Returns(mutualQuery);
        profilesRepo.FindById(2u).Returns(profileQuery);
        unitOfWork.CharacterContactsRepository.Returns(contactsRepo);
        unitOfWork.CharacterProfilesRepository.Returns(profilesRepo);

        var service = new ContactService(unitOfWork, new ContactSessionStore(), NullLogger<ContactService>.Instance);

        var results = await service.FindFriendsByIdAsync(1u, token);

        Assert.HasCount(1, results);
        Assert.AreEqual(2u, results[0].MasterId);
        CollectionAssert.AreEqual(new[] { token }, friendsQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, mutualQuery.ObservedTokens);
        CollectionAssert.AreEqual(new[] { token }, profileQuery.ObservedTokens);

        cts.Cancel();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.FindFriendsByIdAsync(1u, cts.Token).AsTask());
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

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
            new TokenCapturingQueryable<TElement>(inner.CreateQuery<TElement>(expression), this, observedTokens);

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
#pragma warning restore CA2012
