#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using System.Runtime.CompilerServices;
using Hagalaz.Authorization.Messages;
using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Authorization.Consumers;
using Hagalaz.Services.Authorization.Data;
using Hagalaz.Services.Authorization.Services;
using MassTransit;
using Microsoft.EntityFrameworkCore;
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
    public async Task OffenceService_HasActiveBanOffenceAsync_HonorsCancellationToken()
    {
        var options = new DbContextOptionsBuilder<HagalazDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new HagalazDbContext(options);
        dbContext.CharactersOffences.Add(new CharactersOffence
        {
            Id = 1,
            MasterId = 42u,
            OffenceType = CharactersOffence.OffenceTypeEnum.Banned,
            Date = DateTime.Now.AddDays(1),
            Reason = "test"
        });
        await dbContext.SaveChangesAsync();

        var service = new OffenceService(new CharacterUnitOfWork(dbContext));

        Assert.IsTrue(await service.HasActiveBanOffenceAsync(42u, CancellationToken.None));

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
            service.HasActiveBanOffenceAsync(42u, cts.Token).AsTask());
    }

    [TestMethod]
    public async Task GetTokensRequestConsumer_Consume_PropagatesCancellationToken()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var observedToken = CancellationToken.None;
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

        var tokenManager = Substitute.For<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>(
            Substitute.For<IOpenIddictTokenCache<OpenIddictEntityFrameworkCoreToken>>(),
            NullLogger<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictTokenStore<OpenIddictEntityFrameworkCoreToken>>());
        tokenManager.FindAsync("42", "app-id", "valid", null, token)
            .Returns(CaptureTokensAsync(ct => observedToken = ct));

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
        Assert.AreEqual(token, observedToken);
    }

    private static async IAsyncEnumerable<OpenIddictEntityFrameworkCoreToken> CaptureTokensAsync(
        Action<CancellationToken> onEnumerate,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        onEnumerate(cancellationToken);
        await Task.CompletedTask;
        yield break;
    }
}
#pragma warning restore CA2012
