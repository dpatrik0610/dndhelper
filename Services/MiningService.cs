using dndhelper.Database;
using dndhelper.Models;
using dndhelper.Utils;
using MongoDB.Driver;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace dndhelper.Services
{
    public record MiningTripState(int Depth, string Map, List<int> Ladders, List<int> Torches, Dictionary<string, long> Satchel, int? Trader, int? Motherlode, Dictionary<string, long>? Wares, List<string> Boons, Dictionary<string, long> Pile, double? Hp, int? Pos, int? Wyrm = null, int W = MiningRules.MapW, List<int>? HolyTorches = null,
        Dictionary<int, int>? OreBlasts = null, HashSet<int>? CrawledVeins = null);
    public record MiningState(
        Dictionary<string, long> Ores, Dictionary<string, long> Mined, Dictionary<string, int> Gear, int ForgeLevel,
        List<string> Pets, string? Pet, List<int> Pages, bool Firebolt, int Potions, bool FoxRevealed, int DeepestDepth, MiningRules.Stats Stats,
        long Renown, long Swings, long Crits, long NodesBroken, long Kills, MiningTripState? Trip,
        Dictionary<string, long> Feats, List<string> Achievements,
        long Coins, int HouseLevel, int TorchStock, int Belt, Dictionary<string, long> Prices, Dictionary<string, int> Forged, bool Fireball,
        int Revives, int Recalls, Dictionary<string, long> Blessings, int Bombs, int BombCap, int GreaterPotions,
        List<MiningQuest> Quests, int QuestsDone, int WyrmKills, int HolyTorchStock, bool BombPouch, MiningChristmasCalendar Christmas,
        DateTime? DragonFireballReadyAt = null, DateTime? StarfallReadyAt = null);
    public record MiningDigRequest(List<MiningRules.Break>? Breaks, List<int>? Ladders, List<int>? Torches, int Kills, List<int>? Mimics, int Drank,
        Dictionary<string, long>? Feats = null, List<string>? Unlocked = null, int Salamanders = 0, double? Hp = null, int? Pos = null,
        List<MiningRules.Blast>? Bombs = null, int DrankGreater = 0, bool Wyrm = false, List<int>? HolyTorches = null,
        List<MiningRules.Blast>? DragonFireballs = null, List<MiningRules.Blast>? StarfallMeteors = null);
    public record MiningFeatsRequest(Dictionary<string, long>? Feats, List<string>? Unlocked);
    public record MiningDigResult(Dictionary<string, long> Satchel, Dictionary<string, long> Drops, int DeepestDepth, MiningTripState? Trip, int Cores = 0, List<MiningRules.LootFind>? Loot = null, int Diamonds = 0, Dictionary<string, long>? Pile = null, long WyrmCoins = 0, bool Bag = false, List<MiningQuest>? Quests = null,
        Dictionary<string, long>? Feats = null, int? WyrmKills = null, int? TorchStock = null, int? HolyTorchStock = null, int? Bombs = null,
        DateTime? DragonFireballReadyAt = null, DateTime? StarfallReadyAt = null);
    public record MiningTier(int Tier, string Name, Dictionary<string, long>? Cost, MiningRules.Stats Stats);
    public record MiningSlotInfo(string Key, string Noun, string Stat, List<MiningTier> Tiers);
    public record MiningConfig(
        MiningRules.Ore[] Ores, List<MiningSlotInfo> Slots, MiningRules.Forge[] Forges, MiningRules.Pet[] Pets,
        MiningRules.Depth[] Depths, int MapW, int MapH, int LiftX, int LiftY, int FoxNeeds,
        MiningRules.House[] Houses, int MaxTorchStock, long TorchPrice, long PotionPrice, long FireboltPrice, double Overload, double MossBuys,
        Dictionary<string, long> Church, int MaxRevives, int MaxRecalls, int MaxBlessingMinutes, MiningRules.Alloy[] Alloys,
        int HolyTorchFrom, Dictionary<string, long> BombPouchOreCost, int BombPouchCap);
    public record MiningScore(string Username, long Renown, Dictionary<string, int> Gear, int DeepestDepth, long NodesBroken, int ForgeLevel, int HouseLevel, long Coins, long Diamonds, int Achievements);

    public class MiningService
    {
        public static readonly MiningConfig Config = new(
            MiningRules.Ores,
            MiningRules.Slots.Select(s => new MiningSlotInfo(s.Key, s.Noun, s.Stat,
                Enumerable.Range(0, MiningRules.MaxTier + 1).Select(t => new MiningTier(
                    t,
                    MiningRules.GearName(s.Key, t),
                    t == 0 ? null : MiningRules.Cost(s.Key, t),
                    MiningRules.StatsFor(new Dictionary<string, int> { [s.Key] = t }))).ToList())).ToList(),
            MiningRules.Forges,
            MiningRules.Pets,
            MiningRules.Depths,
            MiningRules.MapW, MiningRules.MapH, MiningRules.LiftX, MiningRules.LiftY, MiningRules.FoxNeeds,
            MiningRules.Houses, MiningRules.MaxTorchStock, MiningRules.TorchPrice, MiningRules.PotionPrice, MiningRules.FireboltPrice, MiningRules.Overload, MiningRules.MossBuys,
            MiningRules.ChurchWares, MiningRules.MaxRevives, MiningRules.MaxRecalls, MiningRules.MaxBlessingMinutes, MiningRules.Alloys,
            MiningRules.HolyTorchFrom, MiningRules.BombPouchOreCost, MiningRules.BombPouchCap);

        private static bool _indexesCreated;
        private readonly IMongoCollection<MiningProfile> _profiles;
        private readonly ILogger _logger;

        public MiningService(MongoDbContext context, ILogger logger)
        {
            _profiles = context.GetCollection<MiningProfile>("MiningProfiles");
            _logger = logger;
            if (_indexesCreated) return;
            try
            {
                _profiles.Indexes.CreateOne(new CreateIndexModel<MiningProfile>(
                    Builders<MiningProfile>.IndexKeys.Ascending(p => p.UserId),
                    new CreateIndexOptions { Name = "idx_mining_user", Unique = true }));
                _profiles.Indexes.CreateOne(new CreateIndexModel<MiningProfile>(
                    Builders<MiningProfile>.IndexKeys.Descending(p => p.Renown),
                    new CreateIndexOptions { Name = "idx_mining_renown" }));
            }
            catch (MongoException ex) { _logger.Warning(ex, "Could not create indexes on MiningProfiles"); }
            _indexesCreated = true;
        }

        public async Task<MiningState> GetAsync(string userId, string username)
        {
            for (var attempt = 0; ; attempt++)
            {
                var p = await LoadAsync(userId, username);
                var coinsUpgraded = MiningChristmas.UpgradeClaimedCoins(p);
                if (!MiningQuests.Tend(p, DateTime.UtcNow, Random.Shared) && !coinsUpgraded) return ToState(p);
                try
                {
                    await SaveAsync(p);
                    return ToState(p);
                }
                catch (ConcurrencyException) when (coinsUpgraded && attempt < 2) { }
                catch (ConcurrencyException) { return ToState(await LoadAsync(userId, username)); }
            }
        }

        public Task<MiningState> DescendAsync(string userId, string username, int depth) =>
            UpdateAsync(userId, username, p => MiningRules.Descend(p, depth, Random.Shared));

        public async Task<MiningDigResult> DigAsync(string userId, string username, MiningDigRequest request)
        {
            var p = await LoadAsync(userId, username);
            var now = DateTime.UtcNow;
            MiningQuests.Tend(p, now, Random.Shared);
            MiningRules.RecordFeats(p, request.Feats, request.Unlocked);
            var depthBefore = p.Trip?.Depth ?? 0;
            var killsBefore = p.Kills;
            var outcome = MiningRules.Dig(p, request.Breaks ?? new(), request.Ladders ?? new(), request.Torches ?? new(),
                request.Kills, request.Mimics ?? new(), request.Drank, now, Random.Shared, request.Salamanders, request.Bombs, request.DrankGreater, request.Wyrm, request.HolyTorches, request.DragonFireballs, request.StarfallMeteors);
            MiningQuests.Dug(p, depthBefore, outcome.MinedOre, p.Kills - killsBefore);
            if (outcome.Descended) MiningQuests.Tend(p, now, Random.Shared);
            else MiningRules.Vitals(p, request.Hp, request.Pos);
            await SaveAsync(p);
            if (outcome.Descended) _logger.Information("Mining: {Username} broke through to depth {Depth}", p.Username, p.Trip!.Depth);
            if (outcome.WyrmCoins > 0) _logger.Information("Mining: {Username} slew the Ashen Wyrm at depth {Depth}", p.Username, p.Trip!.Depth);
            var wyrmSlain = outcome.WyrmCoins > 0;
            return new MiningDigResult(p.Trip!.Satchel, outcome.Drops, p.DeepestDepth,
                outcome.Resync || outcome.Descended ? ToTrip(p) : null, outcome.Cores, outcome.Loot, outcome.Diamonds,
                p.Trip.Pile, outcome.WyrmCoins, outcome.Bag, p.Quests,
                wyrmSlain || request.Feats is { Count: > 0 } ? p.Feats : null, wyrmSlain ? p.WyrmKills : null,
                p.TorchStock, p.HolyTorchStock, outcome.Resync || outcome.Descended ? p.Bombs : null, p.DragonFireballReadyAt, p.StarfallReadyAt);
        }

        public Task<(MiningState State, MiningScore Score)> BankAsync(string userId, string username, bool fainted) =>
            UpdateScoredAsync(userId, username, p => MiningRules.Bank(p, fainted));

        public async Task<(MiningState State, MiningScore Score)> CraftAsync(string userId, string username, string slot)
        {
            var result = await UpdateScoredAsync(userId, username, p => MiningRules.Craft(p, slot));
            _logger.Information("Mining: {Username} forged {Gear}", username, MiningRules.GearName(slot, result.State.Gear[slot]));
            return result;
        }

        public Task<MiningState> SmeltAsync(string userId, string username, string key, int count) =>
            UpdateAsync(userId, username, p =>
            {
                MiningRules.Smelt(p, key, count);
                MiningQuests.Smelted(p, key, count);
            });

        public Task<MiningState> AcceptQuestAsync(string userId, string username, string id) =>
            UpdateAsync(userId, username, p => MiningQuests.Accept(p, id, DateTime.UtcNow));

        public Task<MiningState> AbandonQuestAsync(string userId, string username, string id) =>
            UpdateAsync(userId, username, p => MiningQuests.Abandon(p, id, DateTime.UtcNow, Random.Shared));

        public Task<(MiningState State, MiningScore Score)> ClaimChristmasAsync(string userId, string username, int day) =>
            UpdateScoredAsync(userId, username, p => MiningChristmas.Claim(p, day, DateTimeOffset.UtcNow, Random.Shared));

        public async Task<(MiningState State, MiningScore Score)> TurnInQuestAsync(string userId, string username, string id)
        {
            var result = await UpdateScoredAsync(userId, username, p => MiningQuests.TurnIn(p, id, DateTime.UtcNow, Random.Shared));
            _logger.Information("Mining: {Username} finished a job for Captain Morg", username);
            return result;
        }

        public Task<(MiningState State, MiningScore Score)> UpgradeForgeAsync(string userId, string username) =>
            UpdateScoredAsync(userId, username, p =>
            {
                MiningRules.UpgradeForge(p);
                MiningQuests.Tend(p, DateTime.UtcNow, Random.Shared);
            });

        public Task<MiningState> BuyPetAsync(string userId, string username, string key) =>
            UpdateAsync(userId, username, p => MiningRules.BuyPet(p, key));

        public Task<(MiningState State, MiningScore Score)> TradeAsync(string userId, string username, string item) =>
            UpdateScoredAsync(userId, username, p => MiningRules.Trade(p, item));

        public Task<(MiningState State, MiningScore Score)> BuyAsync(string userId, string username, string item, int count) =>
            UpdateScoredAsync(userId, username, p => MiningRules.Buy(p, item, count));

        public Task<(MiningState State, MiningScore Score)> ChurchAsync(string userId, string username, string item, int count) =>
            UpdateScoredAsync(userId, username, p => MiningRules.Church(p, item, DateTime.UtcNow, count));

        public Task<MiningState> ReviveAsync(string userId, string username) =>
            UpdateAsync(userId, username, MiningRules.UseRevive);

        public Task<(MiningState State, MiningScore Score)> RecallAsync(string userId, string username) =>
            UpdateScoredAsync(userId, username, MiningRules.UseRecall);

        public Task<MiningState> TakePileAsync(string userId, string username, Dictionary<string, long> take) =>
            UpdateAsync(userId, username, p => MiningRules.TakePile(p, take));

        public Task<MiningState> DropAsync(string userId, string username, string key, long amount) =>
            UpdateAsync(userId, username, p => MiningRules.Drop(p, key, amount));

        public Task<(MiningState State, MiningScore Score)> MossSellAsync(string userId, string username, string key, long amount) =>
            UpdateScoredAsync(userId, username, p => MiningRules.MossSell(p, key, amount));

        public Task<(MiningState State, MiningScore Score)> SellAsync(string userId, string username, string key, long amount) =>
            UpdateScoredAsync(userId, username, p => MiningRules.Sell(p, key, amount));

        public Task<(MiningState State, MiningScore Score)> UpgradeHouseAsync(string userId, string username) =>
            UpdateScoredAsync(userId, username, MiningRules.UpgradeHouse);

        public async Task<(MiningState State, MiningScore? Score)> RecordFeatsAsync(string userId, string username, MiningFeatsRequest request)
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    var before = 0;
                    var (state, score) = await UpdateScoredAsync(userId, username, p =>
                    {
                        before = p.Achievements.Count;
                        MiningRules.RecordFeats(p, request.Feats, request.Unlocked);
                    });
                    return (state, score.Achievements > before ? score : null);
                }
                catch (ConcurrencyException) when (attempt < 2) { }
            }
        }

        public Task<MiningState> EquipAsync(string userId, string username, string slot, int tier) =>
            UpdateAsync(userId, username, p => MiningRules.Equip(p, slot, tier));

        public Task<MiningState> FollowAsync(string userId, string username, string? key) =>
            UpdateAsync(userId, username, p => MiningRules.Follow(p, key));

        public async Task<List<MiningScore>> ScoreboardAsync()
        {
            var top = await _profiles.Find(p => p.Renown > 0).SortByDescending(p => p.Renown).Limit(100).ToListAsync();
            return top.Select(ToScore).ToList();
        }

        private async Task<(MiningState State, MiningScore Score)> UpdateScoredAsync(string userId, string username, Action<MiningProfile> change)
        {
            var p = await LoadAsync(userId, username);
            MiningQuests.Tend(p, DateTime.UtcNow, Random.Shared);
            change(p);
            await SaveAsync(p);
            return (ToState(p), ToScore(p));
        }

        private async Task<MiningState> UpdateAsync(string userId, string username, Action<MiningProfile> change)
        {
            var p = await LoadAsync(userId, username);
            MiningQuests.Tend(p, DateTime.UtcNow, Random.Shared);
            change(p);
            await SaveAsync(p);
            return ToState(p);
        }

        private async Task<MiningProfile> LoadAsync(string userId, string username)
        {
            var p = await _profiles.Find(x => x.UserId == userId).FirstOrDefaultAsync();
            if (p != null)
            {
                p.Username = username;
                MiningRules.MigrateForge(p);
                return p;
            }
            p = new MiningProfile { UserId = userId, Username = username, ForgeGen = MiningRules.ForgeGen, TokensAt = DateTime.UtcNow, KillTokensAt = DateTime.UtcNow };
            try
            {
                await _profiles.InsertOneAsync(p);
                return p;
            }
            catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                var existing = await _profiles.Find(x => x.UserId == userId).FirstAsync();
                MiningRules.MigrateForge(existing);
                return existing;
            }
        }

        private async Task SaveAsync(MiningProfile p)
        {
            var version = p.Version;
            p.Version++;
            p.UpdatedAt = DateTime.UtcNow;
            var result = await _profiles.ReplaceOneAsync(x => x.Id == p.Id && x.Version == version, p);
            if (result.MatchedCount == 0)
                throw new ConcurrencyException("Your mine changed in another tab. Reloading it.");
        }

        private static MiningTripState? ToTrip(MiningProfile p) =>
            p.Trip is not { } t ? null : new MiningTripState(t.Depth, t.Map, t.Ladders, t.Torches, t.Satchel, t.Trader, t.Motherlode, MiningRules.Wares(p), t.Boons, t.Pile, t.Hp, t.Pos, t.Wyrm, t.W, t.HolyTorches, t.OreBlasts, t.CrawledVeins);

        private static MiningState ToState(MiningProfile p) =>
            new(p.Ores, p.Mined, p.Gear, p.ForgeLevel, p.Pets, p.Pet, p.Pages, p.Firebolt, p.Potions, MiningRules.FoxRevealed(p), p.DeepestDepth,
                MiningRules.StatsFor(p.Gear), p.Renown, p.Swings, p.Crits, p.NodesBroken, p.Kills, ToTrip(p), p.Feats, p.Achievements,
                p.Coins, p.HouseLevel, p.TorchStock, MiningRules.Belt(p), MiningRules.Prices(p), MiningRules.BestGear(p), p.Fireball,
                p.Revives, p.Recalls, MiningRules.BlessingsLeft(p, DateTime.UtcNow), p.Bombs, MiningRules.BombCap(p), p.GreaterPotions,
                p.Quests, p.QuestsDone, p.WyrmKills, p.HolyTorchStock, p.BombPouch, MiningChristmas.Calendar(p, DateTimeOffset.UtcNow), p.DragonFireballReadyAt, p.StarfallReadyAt);

        private static MiningScore ToScore(MiningProfile p) => new(p.Username, p.Renown, MiningRules.BestGear(p), p.DeepestDepth, p.NodesBroken, p.ForgeLevel, p.HouseLevel, p.Coins, p.Mined.GetValueOrDefault(MiningRules.Diamond), p.Achievements.Count);
    }
}
