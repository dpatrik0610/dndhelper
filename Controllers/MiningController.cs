using dndhelper.Core;
using dndhelper.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;

namespace dndhelper.Controllers
{
    [ApiController]
    [Route("api/mining")]
    [Authorize]
    public class MiningController : ControllerBase
    {
        private readonly MiningService _mining;
        private readonly IHubContext<NotificationHub> _hub;

        public MiningController(MiningService mining, IHubContext<NotificationHub> hub)
        {
            _mining = mining;
            _hub = hub;
        }

        private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new System.UnauthorizedAccessException();
        private string Username => User.FindFirstValue(ClaimTypes.Name) ?? "Unknown delver";

        [HttpGet("config")]
        public ActionResult<MiningConfig> Config() => Ok(MiningService.Config);

        [HttpGet("me")]
        public async Task<ActionResult<MiningState>> Me() => Ok(await _mining.GetAsync(UserId, Username));

        [HttpPost("me/descend/{depth:int}")]
        public async Task<ActionResult<MiningState>> Descend(int depth) => Ok(await _mining.DescendAsync(UserId, Username, depth));

        [HttpPost("me/dig")]
        public async Task<ActionResult<MiningDigResult>> Dig([FromBody] MiningDigRequest request) =>
            Ok(await _mining.DigAsync(UserId, Username, request));

        [HttpPost("me/ascend")]
        public Task<ActionResult<MiningState>> Ascend() => Bank(false);

        [HttpPost("me/faint")]
        public Task<ActionResult<MiningState>> Faint() => Bank(true);

        [HttpPost("me/craft/{slot}")]
        public async Task<ActionResult<MiningState>> Craft(string slot)
        {
            var (state, score) = await _mining.CraftAsync(UserId, Username, slot);
            await _hub.Clients.All.SendAsync("MiningScoreChanged", score);
            return Ok(state);
        }

        [HttpPost("me/forge")]
        public async Task<ActionResult<MiningState>> Forge() => Ok(await _mining.UpgradeForgeAsync(UserId, Username));

        [HttpPost("me/pets/{key}")]
        public async Task<ActionResult<MiningState>> BuyPet(string key) => Ok(await _mining.BuyPetAsync(UserId, Username, key));

        [HttpPost("me/trade/{item}")]
        public async Task<ActionResult<MiningState>> Trade(string item) => Ok(await _mining.TradeAsync(UserId, Username, item));

        [HttpPost("me/buy/{item}/{count:int}")]
        public async Task<ActionResult<MiningState>> Buy(string item, int count) => Ok(await _mining.BuyAsync(UserId, Username, item, count));

        [HttpPost("me/sell/{key}/{amount:long}")]
        public async Task<ActionResult<MiningState>> Sell(string key, long amount) => Ok(await _mining.SellAsync(UserId, Username, key, amount));

        [HttpPost("me/house")]
        public async Task<ActionResult<MiningState>> House() => Ok(await _mining.UpgradeHouseAsync(UserId, Username));

        [HttpPost("me/feats")]
        public async Task<ActionResult<MiningState>> Feats([FromBody] MiningFeatsRequest request) =>
            Ok(await _mining.RecordFeatsAsync(UserId, Username, request));

        [HttpPost("me/follow/{key}")]
        public async Task<ActionResult<MiningState>> Follow(string key) =>
            Ok(await _mining.FollowAsync(UserId, Username, key == "none" ? null : key));

        [HttpGet("scoreboard")]
        public async Task<ActionResult<List<MiningScore>>> Scoreboard() => Ok(await _mining.ScoreboardAsync());

        private async Task<ActionResult<MiningState>> Bank(bool fainted)
        {
            var (state, score) = await _mining.BankAsync(UserId, Username, fainted);
            await _hub.Clients.All.SendAsync("MiningScoreChanged", score);
            return Ok(state);
        }
    }
}
