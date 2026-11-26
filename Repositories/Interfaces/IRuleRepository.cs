using dndhelper.Models.RuleModels;
using System.Threading.Tasks;

namespace dndhelper.Repositories.Interfaces
{
    public interface IRuleRepository : IRepository<Rule>
    {
        Task<bool> SlugExistsAsync(string slug, string? campaignId, string? excludeId = null);
    }
}
