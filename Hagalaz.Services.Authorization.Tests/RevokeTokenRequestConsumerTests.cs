#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Authorization.Messages;
using Hagalaz.Services.Authorization.Consumers;
using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Hagalaz.Services.Authorization.Tests;

[TestClass]
public sealed class RevokeTokenRequestConsumerTests
{
    [TestMethod]
    public async Task Consume_RevokesOnlyTheRequestedAuthorization()
    {
        var authorizationManager = CreateAuthorizationManager("authorization-a", "42", "application-id", Statuses.Valid, true);
        var tokenManager = CreateTokenManager();
        var applicationManager = CreateApplicationManager();
        var context = CreateContext("authorization-a");

        await new RevokeTokenRequestConsumer(tokenManager, applicationManager, authorizationManager)
            .Consume(context.Context);

        Assert.IsTrue(context.Response!.Succeeded);
        await tokenManager.Received(1).RevokeByAuthorizationIdAsync(
            "authorization-a", Arg.Any<CancellationToken>());
        await authorizationManager.Received(1).TryRevokeAsync(
            Arg.Is<OpenIddictEntityFrameworkCoreAuthorization>(value => value != null && value.Id == "authorization-a"),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Consume_WhenAuthorizationBelongsToAnotherSubject_DoesNotRevokeAnything()
    {
        var authorizationManager = CreateAuthorizationManager("authorization-a", "99", "application-id", Statuses.Valid, true);
        var tokenManager = CreateTokenManager();
        var applicationManager = CreateApplicationManager();
        var context = CreateContext("authorization-a");

        await new RevokeTokenRequestConsumer(tokenManager, applicationManager, authorizationManager)
            .Consume(context.Context);

        Assert.IsTrue(context.Response!.Succeeded);
        await tokenManager.DidNotReceive().RevokeByAuthorizationIdAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await authorizationManager.DidNotReceive().TryRevokeAsync(
            Arg.Any<OpenIddictEntityFrameworkCoreAuthorization>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Consume_WhenAuthorizationIsUnknown_DoesNotBroadRevokeBySubject()
    {
        var authorizationManager = CreateAuthorizationManager(null, null, null, null, false);
        var tokenManager = CreateTokenManager();
        var applicationManager = CreateApplicationManager();
        var context = CreateContext("missing-authorization");

        await new RevokeTokenRequestConsumer(tokenManager, applicationManager, authorizationManager)
            .Consume(context.Context);

        Assert.IsTrue(context.Response!.Succeeded);
        await tokenManager.DidNotReceive().RevokeByAuthorizationIdAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await tokenManager.DidNotReceive().RevokeBySubjectAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Consume_WhenAuthorizationWasAlreadyRevoked_IsIdempotent()
    {
        var authorizationManager = CreateAuthorizationManager("authorization-a", "42", "application-id", Statuses.Revoked, false);
        var tokenManager = CreateTokenManager();
        var applicationManager = CreateApplicationManager();
        var context = CreateContext("authorization-a");

        await new RevokeTokenRequestConsumer(tokenManager, applicationManager, authorizationManager)
            .Consume(context.Context);

        Assert.IsTrue(context.Response!.Succeeded);
        await tokenManager.Received(1).RevokeByAuthorizationIdAsync(
            "authorization-a", Arg.Any<CancellationToken>());
        await authorizationManager.DidNotReceive().TryRevokeAsync(
            Arg.Any<OpenIddictEntityFrameworkCoreAuthorization>(), Arg.Any<CancellationToken>());
    }

    private static OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken> CreateTokenManager()
    {
        var manager = Substitute.For<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>(
            Substitute.For<IOpenIddictTokenCache<OpenIddictEntityFrameworkCoreToken>>(),
            NullLogger<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictTokenStore<OpenIddictEntityFrameworkCoreToken>>());
        manager.RevokeByAuthorizationIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<long>(1));
        return manager;
    }

    private static OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> CreateApplicationManager()
    {
        var application = new OpenIddictEntityFrameworkCoreApplication { Id = "application-id" };
        var manager = Substitute.For<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>(
            Substitute.For<IOpenIddictApplicationCache<OpenIddictEntityFrameworkCoreApplication>>(),
            NullLogger<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictApplicationStore<OpenIddictEntityFrameworkCoreApplication>>());
        manager.FindByClientIdAsync("world-client", Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<OpenIddictEntityFrameworkCoreApplication?>(application));
        manager.GetIdAsync(application, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<string?>("application-id"));
        return manager;
    }

    private static OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization> CreateAuthorizationManager(
        string? authorizationId,
        string? subject,
        string? applicationId,
        string? status,
        bool tryRevoke)
    {
        var authorization = authorizationId == null
            ? null
            : new OpenIddictEntityFrameworkCoreAuthorization { Id = authorizationId };
        var manager = Substitute.For<OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization>>(
            Substitute.For<IOpenIddictAuthorizationCache<OpenIddictEntityFrameworkCoreAuthorization>>(),
            NullLogger<OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization>>.Instance,
            Substitute.For<IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictAuthorizationStore<OpenIddictEntityFrameworkCoreAuthorization>>());
        manager.FindByIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<OpenIddictEntityFrameworkCoreAuthorization?>(authorization));
        if (authorization != null)
        {
            manager.GetSubjectAsync(authorization, Arg.Any<CancellationToken>())
                .Returns(_ => new ValueTask<string?>(subject));
            manager.GetApplicationIdAsync(authorization, Arg.Any<CancellationToken>())
                .Returns(_ => new ValueTask<string?>(applicationId));
            manager.GetStatusAsync(authorization, Arg.Any<CancellationToken>())
                .Returns(_ => new ValueTask<string?>(status));
            manager.TryRevokeAsync(authorization, Arg.Any<CancellationToken>())
                .Returns(_ => new ValueTask<bool>(tryRevoke));
        }
        return manager;
    }

    private static ContextFixture CreateContext(string authorizationId)
    {
        var context = Substitute.For<ConsumeContext<RevokeTokenRequestMessage>>();
        var fixture = new ContextFixture(context);
        context.Message.Returns(new RevokeTokenRequestMessage("world-client", "42", authorizationId));
        context.CancellationToken.Returns(CancellationToken.None);
        context.RespondAsync(Arg.Any<RevokeTokenResponseMessage>())
            .Returns(callInfo =>
            {
                fixture.Response = callInfo.Arg<RevokeTokenResponseMessage>();
                return Task.CompletedTask;
            });
        return fixture;
    }

    private sealed class ContextFixture
    {
        public ContextFixture(ConsumeContext<RevokeTokenRequestMessage> context) => Context = context;
        public ConsumeContext<RevokeTokenRequestMessage> Context { get; }
        public RevokeTokenResponseMessage? Response { get; set; }
    }
}
#pragma warning restore CA2012
