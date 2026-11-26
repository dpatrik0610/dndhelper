using MongoDB.Bson;
using MongoDB.Driver;
using Serilog;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace dndhelper.Database.Migrations
{
    /// <summary>
    /// Folds the old rule shape (summary, body paragraphs, examples, references, related slugs, source object) into one
    /// markdown `content` field and a `sourceText` string. Only documents without `content` are touched and old fields
    /// are left in place, so it is safe to run on every startup.
    /// </summary>
    public class RuleModelMigration
    {
        private readonly MongoDbContext _db;
        private readonly ILogger _logger;

        public RuleModelMigration(MongoDbContext db, ILogger logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<int> RunAsync()
        {
            var rules = _db.GetCollection<BsonDocument>("Rules");
            var legacy = await rules.Find(Builders<BsonDocument>.Filter.Exists("content", false)).ToListAsync();

            foreach (var doc in legacy)
            {
                var set = new BsonDocument
                {
                    { "content", ContentOf(doc) },
                    { "category", CategoryOf(doc) },
                };
                var source = SourceOf(doc);
                if (source != null) set["sourceText"] = source;

                await rules.UpdateOneAsync(new BsonDocument("_id", doc["_id"]), new BsonDocument("$set", set));
            }

            if (legacy.Count > 0)
                _logger.Information("Rule model migration: {Count} rules converted to markdown", legacy.Count);
            return legacy.Count;
        }

        private static string ContentOf(BsonDocument doc)
        {
            var parts = new List<string>();
            var summary = Str(doc, "summary");
            if (summary.Length > 0) parts.Add(summary);

            parts.AddRange(Array(doc, "body").Select(v => v.ToString()!.Trim()).Where(p => p.Length > 0 && p != summary));

            var examples = Array(doc, "examples").OfType<BsonDocument>().Select(e =>
            {
                var title = Str(e, "title");
                var outcome = Str(e, "outcome");
                var line = (title.Length > 0 ? $"**{title}.** " : "") + Str(e, "description");
                return outcome.Length > 0 ? $"{line} *Outcome: {outcome}*" : line;
            }).Where(l => l.Trim().Length > 0).ToList();
            if (examples.Count > 0)
                parts.Add("### Examples\n\n" + string.Join("\n", examples.Select(e => $"- {e}")));

            var seeAlso = Array(doc, "relatedRuleSlugs").Select(v => v.ToString()!)
                .Where(s => s.Length > 0)
                .Select(s => $"[{s.Replace('-', ' ')}](#{s})")
                .Concat(Array(doc, "references").OfType<BsonDocument>().Select(r => Str(r, "name")).Where(n => n.Length > 0))
                .ToList();
            if (seeAlso.Count > 0)
                parts.Add("**See also:** " + string.Join(", ", seeAlso));

            return string.Join("\n\n", parts);
        }

        private static string CategoryOf(BsonDocument doc)
        {
            var category = Str(doc, "category");
            if (category.Length == 0) return "General";
            return category == category.ToLowerInvariant()
                ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(category)
                : category;
        }

        private static string? SourceOf(BsonDocument doc)
        {
            if (!doc.TryGetValue("source", out var value) || !value.IsBsonDocument) return null;
            var title = Str(value.AsBsonDocument, "title");
            var page = Str(value.AsBsonDocument, "page");
            if (title.Length == 0) return null;
            return page.Length > 0 ? $"{title} p.{page}" : title;
        }

        private static string Str(BsonDocument doc, string field) =>
            doc.TryGetValue(field, out var v) && v.IsString ? v.AsString.Trim() : string.Empty;

        private static IEnumerable<BsonValue> Array(BsonDocument doc, string field) =>
            doc.TryGetValue(field, out var v) && v.IsBsonArray ? v.AsBsonArray : Enumerable.Empty<BsonValue>();
    }
}
