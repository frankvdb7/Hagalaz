using System.Collections.Immutable;
using System.Security.Claims;
using Hagalaz.Authorization.Messages;
using Hagalaz.Services.Authorization.Consumers;
using Hagalaz.Services.Authorization.Mediator.Commands;
using Hagalaz.Services.Authorization.Model;
using MassTransit;
using MassTransit.Mediator;
using NSubstitute;
using OpenIddict.Abstractions;

namespace Hagalaz.Services.Authorization.Tests;

[TestClass]
public sealed class ValidateExistingAuthenticationRequestConsumerTests
{
    [TestMethod]
    public async Task Consume_WhenExistingTokenLookupIsCanceled_PropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var passwordGrant = Substitute.For<IRequestClient<PasswordGrantCommand>>();
        passwordGrant
            .GetResponse<PasswordGrantResult>(
                Arg.Any<PasswordGrantCommand>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<RequestTimeout>())
            .Returns(_ => CreateResponse(new PasswordGrantResult(new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, "42")])))));
        var tokens = Substitute.For<IRequestClient<GetTokensRequestMessage>>();
        tokens
            .GetResponse<GetTokensResponseMessage>(
                Arg.Any<GetTokensRequestMessage>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<RequestTimeout>())
            .Returns(_ => Task.FromException<Response<GetTokensResponseMessage>>(new OperationCanceledException()));
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        mediator.CreateRequestClient<GetTokensRequestMessage>(default).Returns(tokens);
        var context = Substitute.For<ConsumeContext<ValidateExistingAuthenticationRequestMessage>>();
        context.CancellationToken.Returns(cancellation.Token);
        context.Message.Returns(new ValidateExistingAuthenticationRequestMessage(
            "login",
            "password",
            "203.0.113.7",
            ImmutableArray<string>.Empty,
            ImmutableArray.Create("world")));
        var consumer = new ValidateExistingAuthenticationRequestConsumer(mediator);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => consumer.Consume(context));
    }

    [TestMethod]
    public async Task Consume_WhenExistingTokenLookupFails_PropagatesInfrastructureFailure()
    {
        using var cancellation = new CancellationTokenSource();
        var passwordGrant = Substitute.For<IRequestClient<PasswordGrantCommand>>();
        passwordGrant
            .GetResponse<PasswordGrantResult>(
                Arg.Any<PasswordGrantCommand>(),
                cancellation.Token,
                Arg.Any<RequestTimeout>())
            .Returns(_ => CreateResponse(new PasswordGrantResult(new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, "42")])))));
        var expected = new InvalidOperationException("token store unavailable");
        var tokens = Substitute.For<IRequestClient<GetTokensRequestMessage>>();
        tokens
            .GetResponse<GetTokensResponseMessage>(
                Arg.Any<GetTokensRequestMessage>(),
                cancellation.Token,
                Arg.Any<RequestTimeout>())
            .Returns(_ => Task.FromException<Response<GetTokensResponseMessage>>(expected));
        var mediator = Substitute.For<IMediator>();
        mediator.CreateRequestClient<PasswordGrantCommand>(default).Returns(passwordGrant);
        mediator.CreateRequestClient<GetTokensRequestMessage>(default).Returns(tokens);
        var context = Substitute.For<ConsumeContext<ValidateExistingAuthenticationRequestMessage>>();
        context.CancellationToken.Returns(cancellation.Token);
        context.Message.Returns(new ValidateExistingAuthenticationRequestMessage(
            "login",
            "password",
            "203.0.113.7",
            ImmutableArray<string>.Empty,
            ImmutableArray.Create("world")));
        var consumer = new ValidateExistingAuthenticationRequestConsumer(mediator);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => consumer.Consume(context));

        Assert.AreSame(expected, exception);
        await passwordGrant.Received(1).GetResponse<PasswordGrantResult>(
            Arg.Any<PasswordGrantCommand>(),
            cancellation.Token,
            Arg.Any<RequestTimeout>());
        await tokens.Received(1).GetResponse<GetTokensResponseMessage>(
            Arg.Any<GetTokensRequestMessage>(),
            cancellation.Token,
            Arg.Any<RequestTimeout>());
    }

    private static Response<T> CreateResponse<T>(T message) where T : class
    {
        var response = Substitute.For<Response<T>>();
        response.Message.Returns(message);
        return response;
    }
}
