using System.Security.Claims;
using Hagalaz.Data.Entities;
using Hagalaz.Services.Authorization.Mediator.Commands;
using Hagalaz.Services.Authorization.Mediator.Consumers;
using Hagalaz.Services.Authorization.Model;
using MassTransit;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace Hagalaz.Services.Authorization.Tests;

[TestClass]
public sealed class RefreshTokenGrantCommandConsumerTests
{
    [TestMethod]
    public async Task Consume_KeepsOriginalScopesAndResourcesOnRefreshedPrincipal()
    {
        var refreshPrincipal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(OpenIddictConstants.Claims.Subject, "1")], "refresh"));
        refreshPrincipal.SetScopes("cache_api", OpenIddictConstants.Scopes.Roles);
        refreshPrincipal.SetResources("cache-service-1", "hagalaz-web-admin");

        var authentication = Substitute.For<IAuthenticationService>();
        authentication
            .AuthenticateAsync(Arg.Any<HttpContext>(), OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)
            .Returns(AuthenticateResult.Success(new AuthenticationTicket(refreshPrincipal, OpenIddictServerAspNetCoreDefaults.AuthenticationScheme)));
        var httpContext = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddSingleton(authentication).BuildServiceProvider()
        };
        httpContext.Features.Set(new OpenIddictServerAspNetCoreFeature
        {
            Transaction = new OpenIddictServerTransaction { Request = new OpenIddictRequest() }
        });

        var user = new Character();
        var userManager = Substitute.For<UserManager<Character>>(
            Substitute.For<IUserStore<Character>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        var signIn = Substitute.For<SignInManager<Character>>(
            userManager,
            Substitute.For<IHttpContextAccessor>(),
            Substitute.For<IUserClaimsPrincipalFactory<Character>>(),
            null!, null!, null!, null!);
        signIn.ValidateSecurityStampAsync(refreshPrincipal).Returns(user);
        signIn.CanSignInAsync(user).Returns(true);
        signIn.CreateUserPrincipalAsync(user).Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(OpenIddictConstants.Claims.Role, "SystemAdministrator")], "user")));

        RefreshTokenGrantResult? result = null;
        var context = Substitute.For<ConsumeContext<RefreshTokenGrantCommand>>();
        context.Message.Returns(new RefreshTokenGrantCommand());
        context.RespondAsync(Arg.Any<RefreshTokenGrantResult>())
            .Returns(callInfo =>
            {
                result = callInfo.Arg<RefreshTokenGrantResult>();
                return Task.CompletedTask;
            });

        var httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        httpContextAccessor.HttpContext.Returns(httpContext);
        await new RefreshTokenGrantCommandConsumer(httpContextAccessor, signIn)
            .Consume(context);

        Assert.IsNotNull(result?.User);
        CollectionAssert.AreEquivalent(new[] { "cache_api", OpenIddictConstants.Scopes.Roles }, result.User.GetScopes().ToArray());
        CollectionAssert.AreEquivalent(new[] { "cache-service-1", "hagalaz-web-admin" }, result.User.GetResources().ToArray());
        Assert.IsTrue(result.User.FindFirst(OpenIddictConstants.Claims.Role)!.GetDestinations().Contains(OpenIddictConstants.Destinations.AccessToken));
    }
}
