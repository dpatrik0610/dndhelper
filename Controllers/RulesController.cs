using dndhelper.Models.RuleModels;
using dndhelper.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace dndhelper.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/rules")]
    public class RulesController : ControllerBase
    {
        private readonly IRuleService _ruleService;

        public RulesController(IRuleService ruleService)
        {
            _ruleService = ruleService;
        }

        [HttpGet]
        public async Task<ActionResult<List<Rule>>> GetAll() => Ok(await _ruleService.ListAsync());

        [HttpPost]
        public async Task<ActionResult<Rule>> Create([FromBody] Rule request)
        {
            try
            {
                var created = await _ruleService.CreateRuleAsync(request);
                return created == null ? BadRequest("Failed to create rule.") : Ok(created);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<Rule>> Update(string id, [FromBody] Rule request)
        {
            try
            {
                var updated = await _ruleService.UpdateRuleAsync(id, request);
                return updated == null ? NotFound() : Ok(updated);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(string id) =>
            await _ruleService.DeleteAsync(id) ? NoContent() : NotFound();
    }
}
