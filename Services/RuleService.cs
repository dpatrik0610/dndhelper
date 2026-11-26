using dndhelper.Models.RuleModels;
using dndhelper.Repositories.Interfaces;
using dndhelper.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace dndhelper.Services
{
    public class RuleService : BaseService<Rule, IRuleRepository>, IRuleService
    {
        public RuleService(IRuleRepository repository, ILogger logger, IAuthorizationService authorizationService, IHttpContextAccessor httpContextAccessor)
            : base(repository, logger, authorizationService, httpContextAccessor)
        {
        }

        public async Task<List<Rule>> ListAsync()
        {
            var rules = await GetAllInScopeAsync();
            return rules
                .GroupBy(r => r.Slug)
                .Select(g => g.OrderBy(r => r.CampaignId == null).First())
                .OrderBy(r => r.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public async Task<Rule?> CreateRuleAsync(Rule input)
        {
            var rule = new Rule();
            Apply(input, rule);
            await Access.PrepareCreateAsync(rule);
            rule.Slug = await UniqueSlugAsync(Slugify(rule.Title), rule.CampaignId);
            rule.CreatedAt = rule.UpdatedAt = DateTime.UtcNow;
            return await _repository.CreateAsync(rule);
        }

        public async Task<Rule?> UpdateRuleAsync(string id, Rule input)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return null;

            await EnsureWriteAccess(existing);
            Apply(input, existing);
            existing.UpdatedAt = DateTime.UtcNow;
            return await _repository.UpdateAsync(existing);
        }

        private static void Apply(Rule input, Rule target)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (string.IsNullOrWhiteSpace(input.Title)) throw new ArgumentException("Title is required.");

            target.Title = input.Title.Trim();
            target.Category = string.IsNullOrWhiteSpace(input.Category) ? "General" : input.Category.Trim();
            target.Tags = (input.Tags ?? new List<string>())
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            target.Content = input.Content ?? string.Empty;
            target.Source = string.IsNullOrWhiteSpace(input.Source) ? null : input.Source.Trim();
        }

        private static string Slugify(string title)
        {
            var slug = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            return slug.Length == 0 ? "rule" : slug;
        }

        private async Task<string> UniqueSlugAsync(string slug, string? campaignId)
        {
            var candidate = slug;
            for (var n = 2; await _repository.SlugExistsAsync(candidate, campaignId); n++)
                candidate = $"{slug}-{n}";
            return candidate;
        }
    }
}
