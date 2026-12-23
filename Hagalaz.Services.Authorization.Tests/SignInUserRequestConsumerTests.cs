#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using System.Collections.Immutable;
using System.Security.Claims;
using Hagalaz.Authorization.Messages;
using Hagalaz.Services.Authorization.Consumers;
using Hagalaz.Services.Authorization.Mediator.Commands;
using Hagalaz.Services.Authorization.Model;
using Hagalaz.Services.Authorization.Services;
using MassTransit;
using MassTransit.Mediator;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;
using OpenIddict.Server;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace Hagalaz.Services.Authorization.Tests;

[TestClass]
public sealed class SignInUserRequestConsumerTests
{
    [TestMethod]
    public async Task Consume_WhenCredentialsAreInvalid_ReturnsCredentialFailureWithoutCreatingAuthorization()
    {
        var passwordGrant = Substitute.For<IRequestClient<PasswordGrantCommand>>();
        passwordGrant
            .GetResponse<PasswordGrantResult>(
                Arg.Any<PasswordGrantCommand>(), Arg.Any<CancellationToken>(), Arg.Any<RequestTimeout>())
            .Returns(_ => CreateResponse(PasswordGrantResult.CredentialsInvalid));
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = Substitute.For<IOpenIddictService>();
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        var context = CreateContext();

        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            CreateTokenManager(),
            NullLogger<SignInUserRequestConsumer>.Instance);

        await consumer.Consume(context.Context);

        Assert.IsNotNull(context.Response);
        Assert.IsFalse(context.Response!.Succeeded);
        Assert.IsTrue(context.Response.AreCredentialsInvalid);
        await openIddict.DidNotReceive().CreateTransactionAsync();
        await authorizationManager.DidNotReceive().CreateAsync(
            Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<ImmutableArray<string>>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Consume_WhenCredentialsAreValid_ReturnsAuthorizationIdAndAssociatesItWithPrincipal()
    {
        var passwordGrant = CreateSuccessfulPasswordGrant();
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = CreateSuccessfulOpenIddictService();
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        var context = CreateContext();
        var before = DateTimeOffset.UtcNow;

        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            CreateTokenManager(),
            NullLogger<SignInUserRequestConsumer>.Instance);

        await consumer.Consume(context.Context);
        var after = DateTimeOffset.UtcNow;

        Assert.IsNotNull(context.Response);
        Assert.IsTrue(context.Response!.Succeeded);
        Assert.AreEqual("authorization-id", context.Response.AuthorizationId);
        Assert.AreEqual("42", context.Response.Subject);
        Assert.IsGreaterThanOrEqualTo(before.AddHours(1), context.Response.ExpireDate!.Value);
        Assert.IsLessThanOrEqualTo(after.AddHours(1), context.Response.ExpireDate.Value);
        await openIddict.Received(1).DispatchAsync(Arg.Is<ProcessSignInContext>(value =>
            value != null && value.Principal!.GetAuthorizationId() == "authorization-id"));
        await authorizationManager.Received(1).CreateAsync(
            Arg.Is<ClaimsPrincipal>(principal => principal != null && principal.FindFirst(OpenIddictConstants.Claims.Subject)!.Value == "42"),
            "42", "application-id", OpenIddictConstants.AuthorizationTypes.AdHoc,
            Arg.Any<ImmutableArray<string>>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task Consume_WhenExpiresInIsProvided_TreatsItAsSecondsFromSignIn()
    {
        var passwordGrant = CreateSuccessfulPasswordGrant();
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = CreateSuccessfulOpenIddictService(3600);
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        var context = CreateContext();
        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            CreateTokenManager(),
            NullLogger<SignInUserRequestConsumer>.Instance);
        var before = DateTimeOffset.UtcNow;

        await consumer.Consume(context.Context);

        var after = DateTimeOffset.UtcNow;
        Assert.IsNotNull(context.Response);
        Assert.IsTrue(context.Response!.Succeeded);
        Assert.IsGreaterThanOrEqualTo(before.AddSeconds(3600), context.Response.ExpireDate!.Value);
        Assert.IsLessThanOrEqualTo(after.AddSeconds(3600), context.Response.ExpireDate.Value);
    }

    [TestMethod]
    public async Task Consume_WhenTokenGenerationFails_DeletesTheOrphanAuthorization()
    {
        var passwordGrant = CreateSuccessfulPasswordGrant();
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = CreateSuccessfulOpenIddictService();
        openIddict
            .DispatchAsync(Arg.Any<ProcessSignInContext>())
            .Returns(_ => ValueTask.FromException(new InvalidOperationException("token generation failed")));
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        var tokenManager = CreateTokenManager();
        var context = CreateContext();
        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            tokenManager,
            NullLogger<SignInUserRequestConsumer>.Instance);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => consumer.Consume(context.Context));

        await authorizationManager.Received(1).DeleteAsync(
            Arg.Is<OpenIddictEntityFrameworkCoreAuthorization>(authorization => authorization != null && authorization.Id == "authorization-id"),
            Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
        await tokenManager.Received(1).RevokeByAuthorizationIdAsync(
            "authorization-id", Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
    }

    [TestMethod]
    public async Task Consume_WhenAuthorizationIdLookupFails_DeletesTheCreatedAuthorization()
    {
        var passwordGrant = CreateSuccessfulPasswordGrant();
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = CreateSuccessfulOpenIddictService();
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        authorizationManager
            .GetIdAsync(Arg.Any<OpenIddictEntityFrameworkCoreAuthorization>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<string?>((string?)null));
        var tokenManager = CreateTokenManager();
        var context = CreateContext();
        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            tokenManager,
            NullLogger<SignInUserRequestConsumer>.Instance);

        await consumer.Consume(context.Context);

        Assert.IsNotNull(context.Response);
        Assert.IsFalse(context.Response!.Succeeded);
        await authorizationManager.Received(1).DeleteAsync(
            Arg.Is<OpenIddictEntityFrameworkCoreAuthorization>(authorization => authorization != null && authorization.Id == "authorization-id"),
            Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
        await tokenManager.DidNotReceive().RevokeByAuthorizationIdAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
        await openIddict.DidNotReceive().DispatchAsync(Arg.Any<ProcessSignInContext>());
    }

    [TestMethod]
    public async Task Consume_WhenDispatchFailsAfterRequestCancellation_CleansUpWithNonCanceledToken()
    {
        var passwordGrant = CreateSuccessfulPasswordGrant();
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        var openIddict = CreateSuccessfulOpenIddictService();
        openIddict
            .DispatchAsync(Arg.Any<ProcessSignInContext>())
            .Returns(_ => ValueTask.FromException(new InvalidOperationException("token generation failed")));
        var applicationManager = CreateApplicationManager();
        var authorizationManager = CreateAuthorizationManager();
        var tokenManager = CreateTokenManager();
        var context = CreateContext(new CancellationToken(canceled: true));
        var consumer = new SignInUserRequestConsumer(
            mediator,
            openIddict,
            applicationManager,
            authorizationManager,
            tokenManager,
            NullLogger<SignInUserRequestConsumer>.Instance);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => consumer.Consume(context.Context));

        await tokenManager.Received(1).RevokeByAuthorizationIdAsync(
            "authorization-id", Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
        await authorizationManager.Received(1).DeleteAsync(
            Arg.Is<OpenIddictEntityFrameworkCoreAuthorization>(authorization => authorization != null && authorization.Id == "authorization-id"),
            Arg.Is<CancellationToken>(token => !token.IsCancellationRequested));
    }

    private static IRequestClient<PasswordGrantCommand> CreateSuccessfulPasswordGrant()
    {
        var passwordGrant = Substitute.For<IRequestClient<PasswordGrantCommand>>();
        passwordGrant
            .GetResponse<PasswordGrantResult>(
                Arg.Any<PasswordGrantCommand>(), Arg.Any<CancellationToken>(), Arg.Any<RequestTimeout>())
            .Returns(_ => CreateResponse(new PasswordGrantResult(new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, "42")])))));
        return passwordGrant;
    }

    private static IOpenIddictService CreateSuccessfulOpenIddictService(long? expiresIn = null)
    {
        var openIddict = Substitute.For<IOpenIddictService>();
        openIddict
            .CreateTransactionAsync()
            .Returns(_ => new ValueTask<OpenIddictServerTransaction>(new OpenIddictServerTransaction()));
        openIddict
            .DispatchAsync(Arg.Any<ProcessSignInContext>())
            .Returns(callInfo =>
            {
                var context = callInfo.Arg<ProcessSignInContext>()!;
                context.Response.IdToken = "new-id-token";
                context.Response.AccessToken = "new-access-token";
                context.Response.Scope = "openid";
                context.Response.TokenType = "Bearer";
                context.Response.ExpiresIn = expiresIn;
                return ValueTask.CompletedTask;
            });
        return openIddict;
    }

    private static OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> CreateApplicationManager()
    {
        var application = new OpenIddictEntityFrameworkCoreApplication { Id = "application-id" };
        var manager = Substitute.For<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>(
            Substitute.For<IOpenIddictApplicationCache<OpenIddictEntityFrameworkCoreApplication>>(),
            NullLogger<OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication>>.Instance,
            Substitute.For<Microsoft.Extensions.Options.IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictApplicationStore<OpenIddictEntityFrameworkCoreApplication>>());
        manager.FindByClientIdAsync("game-client", Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<OpenIddictEntityFrameworkCoreApplication?>(application));
        manager.GetIdAsync(application, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<string?>("application-id"));
        return manager;
    }

    private static OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken> CreateTokenManager()
    {
        var manager = Substitute.For<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>(
            Substitute.For<IOpenIddictTokenCache<OpenIddictEntityFrameworkCoreToken>>(),
            NullLogger<OpenIddictTokenManager<OpenIddictEntityFrameworkCoreToken>>.Instance,
            Substitute.For<Microsoft.Extensions.Options.IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictTokenStore<OpenIddictEntityFrameworkCoreToken>>());
        manager.RevokeByAuthorizationIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<long>(1));
        return manager;
    }

    private static OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization> CreateAuthorizationManager()
    {
        var authorization = new OpenIddictEntityFrameworkCoreAuthorization { Id = "authorization-id" };
        var manager = Substitute.For<OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization>>(
            Substitute.For<IOpenIddictAuthorizationCache<OpenIddictEntityFrameworkCoreAuthorization>>(),
            NullLogger<OpenIddictAuthorizationManager<OpenIddictEntityFrameworkCoreAuthorization>>.Instance,
            Substitute.For<Microsoft.Extensions.Options.IOptionsMonitor<OpenIddictCoreOptions>>(),
            Substitute.For<IOpenIddictAuthorizationStore<OpenIddictEntityFrameworkCoreAuthorization>>());
        manager.CreateAsync(
                Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<ImmutableArray<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<OpenIddictEntityFrameworkCoreAuthorization>(authorization));
        manager.GetIdAsync(authorization, Arg.Any<CancellationToken>())
            .Returns(_ => new ValueTask<string?>("authorization-id"));
        manager.DeleteAsync(authorization, Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.CompletedTask);
        return manager;
    }

    private static ContextFixture CreateContext(CancellationToken cancellationToken = default)
    {
        var context = Substitute.For<ConsumeContext<SignInUserRequestMessage>>();
        var fixture = new ContextFixture(context);
        context.Message.Returns(CreateRequest());
        context.CancellationToken.Returns(cancellationToken);
        context.RespondAsync(Arg.Any<SignInUserResponseMessage>())
            .Returns(callInfo =>
            {
                fixture.Response = callInfo.Arg<SignInUserResponseMessage>();
                return Task.CompletedTask;
            });
        return fixture;
    }

    private static Response<T> CreateResponse<T>(T message) where T : class
    {
        var response = Substitute.For<Response<T>>();
        response.Message.Returns(message);
        return response;
    }

    private static SignInUserRequestMessage CreateRequest() => new(
        "login", "password", "203.0.113.7", "game-client",
        ImmutableArray.Create("openid"), ImmutableArray.Create("game-client"));

    private sealed class ContextFixture
    {
        public ContextFixture(ConsumeContext<SignInUserRequestMessage> context) => Context = context;
        public ConsumeContext<SignInUserRequestMessage> Context { get; }
        public SignInUserResponseMessage? Response { get; set; }
    }
}
#pragma warning restore CA2012
