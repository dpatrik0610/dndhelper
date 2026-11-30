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
        public Task<ActionResult<MiningState>> Craft(string slot) => Scored(_mining.CraftAsync(UserId, Username, slot));

        [HttpPost("me/forge")]
        public Task<ActionResult<MiningState>> Forge() => Scored(_mining.UpgradeForgeAsync(UserId, Username));

        [HttpPost("me/smelt/{key}/{count:int}")]
        public async Task<ActionResult<MiningState>> Smelt(string key, int count) => Ok(await _mining.SmeltAsync(UserId, Username, key, count));

        [HttpPost("me/pets/{key}")]
        public async Task<ActionResult<MiningState>> BuyPet(string key) => Ok(await _mining.BuyPetAsync(UserId, Username, key));

        [HttpPost("me/trade/{item}")]
        public Task<ActionResult<MiningState>> Trade(string item) => Scored(_mining.TradeAsync(UserId, Username, item));

        [HttpPost("me/pile/take")]
        public async Task<ActionResult<MiningState>> TakePile([FromBody] Dictionary<string, long> take) =>
            Ok(await _mining.TakePileAsync(UserId, Username, take ?? new()));

        [HttpPost("me/drop/{key}/{amount:long}")]
        public async Task<ActionResult<MiningState>> Drop(string key, long amount) => Ok(await _mining.DropAsync(UserId, Username, key, amount));

        [HttpPost("me/moss/sell/{key}/{amount:long}")]
        public Task<ActionResult<MiningState>> MossSell(string key, long amount) => Scored(_mining.MossSellAsync(UserId, Username, key, amount));

        [HttpPost("me/buy/{item}/{count:int}")]
        public Task<ActionResult<MiningState>> Buy(string item, int count) => Scored(_mining.BuyAsync(UserId, Username, item, count));

        [HttpPost("me/church/{item}")]
        public Task<ActionResult<MiningState>> Church(string item, [FromQuery] int count = 1) => Scored(_mining.ChurchAsync(UserId, Username, item, count));

        [HttpPost("me/revive")]
        public async Task<ActionResult<MiningState>> Revive() => Ok(await _mining.ReviveAsync(UserId, Username));

        [HttpPost("me/recall")]
        public Task<ActionResult<MiningState>> Recall() => Scored(_mining.RecallAsync(UserId, Username));

        [HttpPost("me/sell/{key}/{amount:long}")]
        public Task<ActionResult<MiningState>> Sell(string key, long amount) => Scored(_mining.SellAsync(UserId, Username, key, amount));

        [HttpPost("me/house")]
        public Task<ActionResult<MiningState>> House() => Scored(_mining.UpgradeHouseAsync(UserId, Username));

        [HttpPost("me/feats")]
        public async Task<ActionResult<MiningState>> Feats([FromBody] MiningFeatsRequest request)
        {
            var (state, score) = await _mining.RecordFeatsAsync(UserId, Username, request);
            if (score != null) await _hub.Clients.All.SendAsync("MiningScoreChanged", score);
            return Ok(state);
        }

        [HttpPost("me/equip/{slot}/{tier:int}")]
        public async Task<ActionResult<MiningState>> Equip(string slot, int tier) => Ok(await _mining.EquipAsync(UserId, Username, slot, tier));

        [HttpPost("me/follow/{key}")]
        public async Task<ActionResult<MiningState>> Follow(string key) =>
            Ok(await _mining.FollowAsync(UserId, Username, key == "none" ? null : key));

        [HttpPost("me/quests/{id}/accept")]
        public async Task<ActionResult<MiningState>> AcceptQuest(string id) => Ok(await _mining.AcceptQuestAsync(UserId, Username, id));

        [HttpPost("me/quests/{id}/abandon")]
        public async Task<ActionResult<MiningState>> AbandonQuest(string id) => Ok(await _mining.AbandonQuestAsync(UserId, Username, id));

        [HttpPost("me/quests/{id}/turnin")]
        public Task<ActionResult<MiningState>> TurnInQuest(string id) => Scored(_mining.TurnInQuestAsync(UserId, Username, id));

        [HttpPost("me/christmas/{day:int}")]
        public Task<ActionResult<MiningState>> ClaimChristmas(int day) => Scored(_mining.ClaimChristmasAsync(UserId, Username, day));

        [HttpGet("scoreboard")]
        public async Task<ActionResult<List<MiningScore>>> Scoreboard() => Ok(await _mining.ScoreboardAsync());

        private Task<ActionResult<MiningState>> Bank(bool fainted) => Scored(_mining.BankAsync(UserId, Username, fainted));

        private async Task<ActionResult<MiningState>> Scored(Task<(MiningState State, MiningScore Score)> work)
        {
            var (state, score) = await work;
            await _hub.Clients.All.SendAsync("MiningScoreChanged", score);
            return Ok(state);
        }
    }
}
