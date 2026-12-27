namespace Hagalaz.Services.Contacts.Services
{
    public interface IContactSessionService
    {
        public Task AddLobbySession(int worldId, string worldInstanceId, long worldGeneration, uint masterId, long sessionGeneration, string connectionId, CancellationToken cancellationToken = default);
        public Task AddWorldSession(int worldId, string worldInstanceId, long worldGeneration, uint masterId, long sessionGeneration, string connectionId, CancellationToken cancellationToken = default);
        public Task RemoveSession(uint masterId, long sessionGeneration, string connectionId, CancellationToken cancellationToken = default);
        public Task RemoveWorldSessions(int worldId, string worldInstanceId, long worldGeneration, CancellationToken cancellationToken = default);
    }
}
