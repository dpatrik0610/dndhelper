using dndhelper.Authentication;
using dndhelper.Database;
using MongoDB.Driver;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace dndhelper.Repositories;

public sealed class RefreshSessionRepository(MongoDbContext context)
{
    internal const string CollectionName = "RefreshSessions";
    private readonly IMongoCollection<RefreshSession> _sessions = context.GetCollection<RefreshSession>(CollectionName);
    private readonly SemaphoreSlim _indexLock = new(1);
    private bool _indexCreated;

    internal async Task InsertAsync(RefreshSession session)
    {
        if (!Volatile.Read(ref _indexCreated))
        {
            await _indexLock.WaitAsync();
            try
            {
                if (!_indexCreated)
                {
                    await _sessions.Indexes.CreateOneAsync(new CreateIndexModel<RefreshSession>(
                        Builders<RefreshSession>.IndexKeys.Ascending(s => s.ExpiresAt),
                        new CreateIndexOptions { ExpireAfter = TimeSpan.Zero }));
                    Volatile.Write(ref _indexCreated, true);
                }
            }
            finally
            {
                _indexLock.Release();
            }
        }

        await _sessions.InsertOneAsync(session);
    }

    internal async Task<RefreshSession?> FindAsync(string id, DateTime now) =>
        await _sessions.Find(s => s.Id == id && s.ExpiresAt > now).FirstOrDefaultAsync();

    internal async Task<bool> RotateAsync(RefreshSession session, string nextHash, DateTime now, DateTime expiresAt)
    {
        var changes = Builders<RefreshSession>.Update
            .Set(s => s.PreviousTokenHash, session.TokenHash)
            .Set(s => s.TokenHash, nextHash)
            .Set(s => s.RotatedAt, now)
            .Set(s => s.ExpiresAt, expiresAt);
        var result = await _sessions.UpdateOneAsync(
            s => s.Id == session.Id && s.TokenHash == session.TokenHash && s.ExpiresAt > now, changes);
        return result.MatchedCount == 1;
    }

    internal Task RevokeAsync(string id, string tokenHash) =>
        _sessions.DeleteOneAsync(s => s.Id == id && (s.TokenHash == tokenHash || s.PreviousTokenHash == tokenHash));
}
