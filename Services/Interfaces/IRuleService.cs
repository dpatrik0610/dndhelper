using dndhelper.Models.RuleModels;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace dndhelper.Services.Interfaces
{
    public interface IRuleService : IBaseService<Rule>
    {
        Task<List<Rule>> ListAsync();
        Task<Rule?> CreateRuleAsync(Rule input);
        Task<Rule?> UpdateRuleAsync(string id, Rule input);
    }
}
