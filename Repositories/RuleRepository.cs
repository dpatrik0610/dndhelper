using dndhelper.Database;
using dndhelper.Models.RuleModels;
using dndhelper.Repositories.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using MongoDB.Bson;
using MongoDB.Driver;
using Serilog;
using System.Threading.Tasks;

namespace dndhelper.Repositories
{
    public class RuleRepository : MongoRepository<Rule>, IRuleRepository
    {
        private static bool _indexesCreated;

        public RuleRepository(MongoDbContext context, IMemoryCache cache, ILogger logger)
            : base(logger, cache, context, "Rules")
        {
            EnsureIndexes();
        }

        /// <summary>Slugs are unique per campaign (core counts as its own campaign).</summary>
        public async Task<bool> SlugExistsAsync(string slug, string? campaignId, string? excludeId = null)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return false;

            var filter = Builders<Rule>.Filter.Eq(r => r.Slug, slug)
                & new BsonDocument("CampaignId", campaignId == null ? BsonNull.Value : ObjectId.Parse(campaignId));

            if (!string.IsNullOrWhiteSpace(excludeId))
                filter &= Builders<Rule>.Filter.Ne(r => r.Id, excludeId);

            return await _collection.CountDocumentsAsync(filter) > 0;
        }

        private void EnsureIndexes()
        {
            if (_indexesCreated)
                return;

            try { _collection.Indexes.DropOne("idx_rules_slug_unique"); }
            catch (MongoCommandException) { }

            _collection.Indexes.CreateOne(new CreateIndexModel<Rule>(
                Builders<Rule>.IndexKeys.Ascending(r => r.CampaignId).Ascending(r => r.Slug),
                new CreateIndexOptions { Name = "idx_rules_campaign_slug_unique", Unique = true }));

            _indexesCreated = true;
        }
    }
}
