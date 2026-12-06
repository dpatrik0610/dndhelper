using dndhelper.Authentication;
using dndhelper.Models;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace dndhelper.Repositories.Interfaces
{
    public interface IUserRepository : IRepository<User>
    {
        Task<User> GetByUsernameAsync(string username);
        Task<User?> GetActiveForAuthenticationAsync(string id);
        Task<bool> CheckUserExists(string username);
        Task UpdateCharacterIds(User user, List<string> characterIds);
        /// <summary>Atomically adds a character to the user's list (no-op if already there).</summary>
        Task AddCharacterIdAsync(string userId, string characterId);
        Task RemoveCharacterIdAsync(string userId, string characterId);
        Task UpdateCampaignIds(User user, List<string> campaignIds);
        Task RefreshLastLogin(string username);
        Task LogicDeleteAsync(User user);
        /// <summary>Atomically adds one catch of a critter; returns the user (username + counts only).</summary>
        Task<User> IncrementCritterAsync(string userId, string critter);
        /// <summary>Active users with at least one catch (username + counts only).</summary>
        Task<List<User>> GetCritterCatchersAsync();
        Task LogCritterCatchAsync(CritterCatch entry);
        Task<List<CritterCatch>> GetRecentCritterCatchesAsync(string userId, int limit, CancellationToken cancellationToken);
        Task<List<CritterCatch>> GetRecentDecoyClaimsAsync(string userId, DateTime since, int limit);
        Task<Dictionary<string, double?>> GetAverageCritterCatchTimesAsync(string? userId = null);
    }
}
