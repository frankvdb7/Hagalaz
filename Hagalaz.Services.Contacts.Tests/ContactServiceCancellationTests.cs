#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
using Hagalaz.Data.Entities;
using Hagalaz.Services.Contacts.Data;
using Hagalaz.Services.Contacts.Services;
using Hagalaz.Services.Contacts.Services.Model;
using Hagalaz.Services.Contacts.Store;
using Hagalaz.Services.GameWorld.Tests;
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
        var contactQuery = new TestAsyncEnumerable<CharactersContact>([existingContact]);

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
        var profileQuery = new TestAsyncEnumerable<CharactersProfile>([profile]);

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
        var friendsQuery = new TestAsyncEnumerable<CharactersContact>([friend]);
        var mutualQuery = new TestAsyncEnumerable<CharactersContact>([]);
        var profileQuery = new TestAsyncEnumerable<CharactersProfile>([]);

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
}
#pragma warning restore CA2012
