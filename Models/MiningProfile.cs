using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Options;
using System;
using System.Collections.Generic;

namespace dndhelper.Models
{
    public class MiningProfile
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public Dictionary<string, long> Ores { get; set; } = new();
        public Dictionary<string, long> Mined { get; set; } = new();
        public Dictionary<string, int> Gear { get; set; } = new();
        public Dictionary<string, int> Forged { get; set; } = new();
        public int ForgeLevel { get; set; } = 1;
        public int ForgeGen { get; set; }
        public List<string> Pets { get; set; } = new();
        public string? Pet { get; set; }
        public List<int> Pages { get; set; } = new();
        public bool Firebolt { get; set; }
        public bool Fireball { get; set; }
        public DateTime? DragonFireballReadyAt { get; set; }
        public DateTime? StarfallReadyAt { get; set; }
        public int Potions { get; set; }
        public int GreaterPotions { get; set; }
        public int Revives { get; set; }
        public int Recalls { get; set; }
        public int Bombs { get; set; }
        public bool BombPouch { get; set; }
        public int WyrmKills { get; set; }
        public Dictionary<string, DateTime> Blessings { get; set; } = new();
        public long Coins { get; set; }
        public int ChristmasClaimYear { get; set; }
        public List<int> ChristmasClaimedDays { get; set; } = new();
        public int ChristmasBlessingDay { get; set; }
        [BsonIgnoreIfDefault]
        public bool ChristmasCoinsRebalanced { get; set; }
        public int HouseLevel { get; set; } = 1;
        public int TorchStock { get; set; } = 12;
        public int HolyTorchStock { get; set; }
        public MiningTrip? Trip { get; set; }
        public double Tokens { get; set; }
        public DateTime TokensAt { get; set; } = DateTime.UtcNow;
        public double KillTokens { get; set; }
        public DateTime KillTokensAt { get; set; } = DateTime.UtcNow;
        public long Renown { get; set; }
        public long Swings { get; set; }
        public long Crits { get; set; }
        public long NodesBroken { get; set; }
        public long Kills { get; set; }
        public int DeepestDepth { get; set; } = 1;
        public Dictionary<string, long> Feats { get; set; } = new();
        public List<string> Achievements { get; set; } = new();
        public List<MiningQuest> Quests { get; set; } = new();
        public string QuestBoard { get; set; } = string.Empty;
        public int QuestsDone { get; set; }
        public int Version { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public class MiningQuest
    {
        public string Id { get; set; } = string.Empty;
        public string Rank { get; set; } = "easy";
        public string Title { get; set; } = string.Empty;
        public string Line { get; set; } = string.Empty;
        public int Depth { get; set; } = 1;
        public List<MiningQuestNeed> Needs { get; set; } = new();
        public long Coins { get; set; }
        public Dictionary<string, long> Reward { get; set; } = new();
        public int Minutes { get; set; }
        public DateTime? Due { get; set; }
        public DateTime? Opens { get; set; }
    }

    public class MiningQuestNeed
    {
        public string Kind { get; set; } = "ore";
        public string Key { get; set; } = string.Empty;
        public long Count { get; set; }
        public long Done { get; set; }
    }

    public class MiningTrip
    {
        public int Depth { get; set; } = 1;
        public string Map { get; set; } = string.Empty;
        [BsonDictionaryOptions(DictionaryRepresentation.ArrayOfArrays)]
        public Dictionary<int, int> OreBlasts { get; set; } = new();
        public HashSet<int> CrawledVeins { get; set; } = new();
        public List<int> Ladders { get; set; } = new();
        public List<int> Torches { get; set; } = new();
        public List<int> HolyTorches { get; set; } = new();
        public int? Trader { get; set; }
        public int? Motherlode { get; set; }
        public int? Wyrm { get; set; }
        public int W { get; set; } = dndhelper.Services.MiningRules.MapW;
        public Dictionary<string, long> Satchel { get; set; } = new();
        public Dictionary<string, long> Pile { get; set; } = new();
        public List<string> Boons { get; set; } = new();
        public double? Hp { get; set; }
        public int? Pos { get; set; }
    }
}
