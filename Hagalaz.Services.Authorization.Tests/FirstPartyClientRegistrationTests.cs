#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Services.Authorization.Services;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using OpenIddict.Abstractions;
using OpenIddictConstants = OpenIddict.Abstractions.OpenIddictConstants;
using HagalazScopes = Hagalaz.Authorization.Constants.Scopes;

namespace Hagalaz.Services.Authorization.Tests
{
    [TestClass]
    public sealed class FirstPartyClientRegistrationTests
    {
        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenAllClientsAreMissing_CreatesClientsWithSeparatePermissions()
        {
            // Arrange
            var applicationManager = Substitute.For<IOpenIddictApplicationManager>();
            applicationManager
                .FindByClientIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult<object?>(null));

            var createdDescriptors = new Dictionary<string, OpenIddictApplicationDescriptor>();
            applicationManager
                .CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                {
                    var descriptor = callInfo.Arg<OpenIddictApplicationDescriptor>()!;
                    createdDescriptors.Add(descriptor.ClientId!, descriptor);
                    return ValueTask.FromResult(new object());
                });

            var registration = CreateRegistration(applicationManager);

            // Act
            await registration.RegisterIfMissingAsync();

            // Assert
            Assert.AreEqual(4, createdDescriptors.Count);
            AssertClientDescriptor(createdDescriptors["storm-app"], "storm-app", HagalazScopes.CharactersApi);
            AssertClientDescriptor(
                createdDescriptors["storm-admin"],
                "storm-admin",
                HagalazScopes.CharactersApi,
                HagalazScopes.CacheApi);
            AssertIntrospectionClientDescriptor(createdDescriptors["cache-service-1"], "cache-service-test-secret");
            AssertIntrospectionClientDescriptor(createdDescriptors["characters-service-1"], "characters-service-test-secret");
        }

        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenNormalClientHasCachePermission_RemovesOnlyThatPermission()
        {
            // Arrange
            var existingNormalClient = new object();
            var existingCacheServiceClient = new object();
            var applicationManager = CreateManager(existingNormalClient, existingAdminClient: null, existingCacheServiceClient, cacheSecretMatches: true);
            SetupPopulate(applicationManager, existingNormalClient, descriptor =>
            {
                descriptor.ApplicationType = OpenIddictConstants.ApplicationTypes.Web;
                descriptor.ClientId = "storm-app";
                descriptor.ClientType = OpenIddictConstants.ClientTypes.Public;
                descriptor.ClientSecret = "preserved-secret";
                descriptor.DisplayName = "Existing normal client";
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + HagalazScopes.CharactersApi);
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + HagalazScopes.CacheApi);
            });
            var updated = CaptureUpdate(applicationManager, existingNormalClient);
            applicationManager
                .CreateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult(new object()));

            var registration = CreateRegistration(applicationManager);

            // Act
            await registration.RegisterIfMissingAsync();

            // Assert
            var updatedDescriptor = updated();
            Assert.IsNotNull(updatedDescriptor);
            Assert.AreEqual("storm-app", updatedDescriptor.ClientId);
            Assert.AreEqual("Existing normal client", updatedDescriptor.DisplayName);
            Assert.AreEqual("preserved-secret", updatedDescriptor.ClientSecret);
            CollectionAssert.AreEquivalent(
                new[]
                {
                    OpenIddictConstants.Permissions.Prefixes.Scope + HagalazScopes.CharactersApi
                },
                updatedDescriptor.Permissions.ToArray());
            await applicationManager.Received(1).UpdateAsync(
                existingNormalClient,
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
            await applicationManager.Received(1).CreateAsync(
                Arg.Is<OpenIddictApplicationDescriptor>(descriptor => descriptor != null && descriptor.ClientId == "storm-admin"),
                Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenBothClientsExistWithoutScopeDrift_LeavesThemUnchanged()
        {
            // Arrange
            var existingNormalClient = new object();
            var existingCacheServiceClient = new object();
            var applicationManager = CreateManager(existingNormalClient, new object(), existingCacheServiceClient, cacheSecretMatches: true);
            SetupPopulate(applicationManager, existingNormalClient, descriptor =>
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + HagalazScopes.CharactersApi));

            var registration = CreateRegistration(applicationManager);

            // Act
            await registration.RegisterIfMissingAsync();

            // Assert
            await applicationManager.DidNotReceive().CreateAsync(
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
            await applicationManager.DidNotReceive().UpdateAsync(
                Arg.Any<object>(),
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
            await applicationManager.Received(1).PopulateAsync(
                Arg.Any<OpenIddictApplicationDescriptor>(),
                existingNormalClient,
                Arg.Any<CancellationToken>());
            await applicationManager.Received(1).FindByClientIdAsync("storm-admin", Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenCacheClientSecretChanged_UpdatesSecretAndPreservesPermissions()
        {
            var existingNormalClient = new object();
            var existingCacheServiceClient = new object();
            var applicationManager = CreateManager(existingNormalClient, new object(), existingCacheServiceClient, cacheSecretMatches: false);
            SetupPopulate(applicationManager, existingNormalClient, descriptor =>
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + HagalazScopes.CharactersApi));
            SetupPopulate(applicationManager, existingCacheServiceClient, descriptor =>
            {
                descriptor.ApplicationType = OpenIddictConstants.ApplicationTypes.Web;
                descriptor.ClientId = "cache-service-1";
                descriptor.ClientType = OpenIddictConstants.ClientTypes.Confidential;
                descriptor.DisplayName = "Hagalaz Cache Service";
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Introspection);
            });
            var updated = CaptureUpdate(applicationManager, existingCacheServiceClient);

            var registration = CreateRegistration(applicationManager);

            await registration.RegisterIfMissingAsync();

            var updatedDescriptor = updated();
            Assert.IsNotNull(updatedDescriptor);
            Assert.AreEqual("cache-service-test-secret", updatedDescriptor.ClientSecret);
            Assert.AreEqual(OpenIddictConstants.ApplicationTypes.Web, updatedDescriptor.ApplicationType);
            Assert.AreEqual(OpenIddictConstants.ClientTypes.Confidential, updatedDescriptor.ClientType);
            CollectionAssert.AreEquivalent(
                new[] { OpenIddictConstants.Permissions.Endpoints.Introspection },
                updatedDescriptor.Permissions.ToArray());
            await applicationManager.Received(1).UpdateAsync(
                existingCacheServiceClient,
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
            await applicationManager.DidNotReceive().CreateAsync(
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenCharactersClientSecretChanged_UpdatesOnlyCharactersSecret()
        {
            var existingCharactersClient = new object();
            var applicationManager = CreateManager(
                new object(), new object(), new object(), cacheSecretMatches: true,
                existingCharactersClient, charactersSecretMatches: false);
            SetupPopulate(applicationManager, existingCharactersClient, descriptor =>
            {
                descriptor.ClientId = "characters-service-1";
                descriptor.ClientType = OpenIddictConstants.ClientTypes.Confidential;
                descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.Introspection);
            });
            var updated = CaptureUpdate(applicationManager, existingCharactersClient);

            await CreateRegistration(applicationManager).RegisterIfMissingAsync();

            var updatedDescriptor = updated();
            Assert.IsNotNull(updatedDescriptor);
            Assert.AreEqual("characters-service-test-secret", updatedDescriptor.ClientSecret);
            CollectionAssert.AreEquivalent(
                new[] { OpenIddictConstants.Permissions.Endpoints.Introspection },
                updatedDescriptor.Permissions.ToArray());
            await applicationManager.Received(1).UpdateAsync(
                existingCharactersClient,
                Arg.Any<OpenIddictApplicationDescriptor>(),
                Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task RegisterIfMissingAsync_WhenCharactersSecretIsMissing_Throws()
        {
            var applicationManager = Substitute.For<IOpenIddictApplicationManager>();
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Security:Introspection:ClientSecret"] = "cache-service-test-secret"
                })
                .Build();
            var registration = new FirstPartyClientRegistration(applicationManager, configuration);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => registration.RegisterIfMissingAsync());
        }

        /// <summary>A manager that finds the given clients (null when missing) and checks the cache client's secret.</summary>
        private static IOpenIddictApplicationManager CreateManager(
            object? existingNormalClient,
            object? existingAdminClient,
            object existingCacheServiceClient,
            bool cacheSecretMatches,
            object? existingCharactersServiceClient = null,
            bool charactersSecretMatches = true)
        {
            existingCharactersServiceClient ??= new object();
            var applicationManager = Substitute.For<IOpenIddictApplicationManager>();
            foreach (var (clientId, client) in new[] { ("storm-app", existingNormalClient), ("storm-admin", existingAdminClient), ("cache-service-1", existingCacheServiceClient), ("characters-service-1", existingCharactersServiceClient) })
            {
                applicationManager
                    .FindByClientIdAsync(clientId, Arg.Any<CancellationToken>())
                    .Returns(_ => ValueTask.FromResult(client));
            }
            applicationManager
                .ValidateClientSecretAsync(
                    existingCacheServiceClient,
                    "cache-service-test-secret",
                    Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult(cacheSecretMatches));
            applicationManager
                .ValidateClientSecretAsync(
                    existingCharactersServiceClient,
                    "characters-service-test-secret",
                    Arg.Any<CancellationToken>())
                .Returns(_ => ValueTask.FromResult(charactersSecretMatches));
            return applicationManager;
        }

        private static void SetupPopulate(IOpenIddictApplicationManager applicationManager, object client, Action<OpenIddictApplicationDescriptor> populate)
        {
            applicationManager
                .PopulateAsync(Arg.Any<OpenIddictApplicationDescriptor>(), client, Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                {
                    populate(callInfo.Arg<OpenIddictApplicationDescriptor>()!);
                    return ValueTask.CompletedTask;
                });
        }

        /// <summary>Captures the descriptor passed to UpdateAsync for the client; call the returned function after the act step.</summary>
        private static Func<OpenIddictApplicationDescriptor?> CaptureUpdate(IOpenIddictApplicationManager applicationManager, object client)
        {
            OpenIddictApplicationDescriptor? updated = null;
            applicationManager
                .UpdateAsync(client, Arg.Any<OpenIddictApplicationDescriptor>(), Arg.Any<CancellationToken>())
                .Returns(callInfo =>
                {
                    updated = callInfo.Arg<OpenIddictApplicationDescriptor>();
                    return ValueTask.CompletedTask;
                });
            return () => updated;
        }

        private static void AssertClientDescriptor(
            OpenIddictApplicationDescriptor descriptor,
            string clientId,
            params string[] apiScopes)
        {
            Assert.AreEqual(OpenIddictConstants.ApplicationTypes.Web, descriptor.ApplicationType);
            Assert.AreEqual(clientId, descriptor.ClientId);
            Assert.AreEqual(OpenIddictConstants.ClientTypes.Public, descriptor.ClientType);
            Assert.IsNull(descriptor.ClientSecret);

            var expectedPermissions = new List<string>
            {
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.Endpoints.EndSession,
                OpenIddictConstants.Permissions.GrantTypes.Password,
                OpenIddictConstants.Permissions.GrantTypes.RefreshToken,
                OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.Email,
                OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.Profile,
                OpenIddictConstants.Permissions.Prefixes.Scope + OpenIddictConstants.Scopes.Roles
            };

            foreach (var scope in apiScopes)
            {
                expectedPermissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + scope);
            }

            CollectionAssert.AreEquivalent(expectedPermissions, descriptor.Permissions.ToArray());
        }

        private static void AssertIntrospectionClientDescriptor(OpenIddictApplicationDescriptor descriptor, string expectedSecret)
        {
            Assert.AreEqual(OpenIddictConstants.ApplicationTypes.Web, descriptor.ApplicationType);
            Assert.AreEqual(OpenIddictConstants.ClientTypes.Confidential, descriptor.ClientType);
            Assert.AreEqual(expectedSecret, descriptor.ClientSecret);
            CollectionAssert.AreEquivalent(
                new[] { OpenIddictConstants.Permissions.Endpoints.Introspection },
                descriptor.Permissions.ToArray());
        }

        private static FirstPartyClientRegistration CreateRegistration(IOpenIddictApplicationManager applicationManager)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Security:Introspection:ClientSecret"] = "cache-service-test-secret",
                    ["Security:Introspection:CharactersClientSecret"] = "characters-service-test-secret"
                })
                .Build();

            return new FirstPartyClientRegistration(applicationManager, configuration);
        }
    }
}
#pragma warning restore CA2012
