using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace Hagalaz.Services.GameWorld.Tests;

internal sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    private readonly IQueryProvider _provider;

    public List<CancellationToken> ObservedTokens { get; }

    public TestAsyncEnumerable(IEnumerable<T> enumerable, List<CancellationToken>? observedTokens = null) : base(enumerable)
    {
        ObservedTokens = observedTokens ?? [];
        _provider = new TestAsyncQueryProvider<T>(this, ObservedTokens);
    }

    public TestAsyncEnumerable(Expression expression, List<CancellationToken>? observedTokens = null) : base(expression)
    {
        ObservedTokens = observedTokens ?? [];
        _provider = new TestAsyncQueryProvider<T>(this, ObservedTokens);
    }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        ObservedTokens.Add(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new TestAsyncEnumerator<T>(((IEnumerable<T>)this).GetEnumerator(), cancellationToken);
    }

    IQueryProvider IQueryable.Provider => _provider;
}

file sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner, CancellationToken token) : IAsyncEnumerator<T>
{
    public T Current => inner.Current;

    public ValueTask<bool> MoveNextAsync()
    {
        token.ThrowIfCancellationRequested();
        return new(inner.MoveNext());
    }

    public ValueTask DisposeAsync()
    {
        inner.Dispose();
        return ValueTask.CompletedTask;
    }
}

file sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner, List<CancellationToken> observedTokens) : IAsyncQueryProvider
{
    public IQueryable CreateQuery(Expression expression)
    {
        var elementType = expression.Type.GetGenericArguments()[0];
        var queryType = typeof(TestAsyncEnumerable<>).MakeGenericType(elementType);
        return (IQueryable)Activator.CreateInstance(queryType, expression, observedTokens)!;
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
        new TestAsyncEnumerable<TElement>(expression, observedTokens);

    public object? Execute(Expression expression) => inner.Execute(expression);

    public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        observedTokens.Add(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = inner.Execute(expression);
        return (TResult)typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, [executionResult])!;
    }
}
