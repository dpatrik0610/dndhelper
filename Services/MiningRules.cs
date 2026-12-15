using dndhelper.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace dndhelper.Services
{
    public static class MiningRules
    {
        public sealed record Ore(string Key, string Name, string Color, string Lore, long Hardness, long Value, int BombHits, bool Crawls);
        public sealed record Slot(string Key, string Noun, string Starter, string Stat, double CostMult);
        public sealed record Stats(long Power, int SwingMs, double Light, long MaxHp, double CritZone, double CritMult, double Luck, double Yield, int Capacity, int MaxDepth, int Reach, bool Wide, bool Vein, bool Cleave, int OreSight, int SetBonus, double Armor, bool ChainCrit, double DashMult, int DashTiles, int DashMs);
        public sealed record Forge(int Level, string Name, double Discount, Dictionary<string, long>? Cost, long CoinCost)
        {
            public int MaxTier => Level;
        }
        public sealed record Alloy(string Key, string Name, string Color, string Lore, int Tier, Dictionary<string, long> Recipe);
        public sealed record Pet(string Key, string Name, int Tier, bool Mythic, Dictionary<string, long> Cost);
        public sealed record House(int Level, string Name, long Cost, double SellBonus, int Belt);
        public sealed record Depth(int Number, string Name, long StoneHp, long SealHp, long MonsterHp, long MonsterDamage, long KillLoot);
        public sealed record Break(int I, int S, int C, int? CrawlTo = null);
        public sealed record Blast(int I, int After);
        public sealed record LootFind(int I, Dictionary<string, long> Ores);
        public sealed record DigOutcome(Dictionary<string, long> Drops, IReadOnlyDictionary<string, long> MinedOre,
            bool Resync, bool Descended, int Cores = 0, List<LootFind>? Loot = null, int Diamonds = 0, long WyrmCoins = 0, bool Bag = false);

        public const int MaxTier = 10;
        public const int MaxDepth = 10;
        public const int MaxForge = 10;
        public const int Burst = 24;
        public const int KillBurst = 6;
        public const double KillEverySeconds = 5;
        public const int MapW = 80;
        public const int MapH = 50;
        public const int BigFrom = 5;
        public const int TallFrom = 7;
        public static (int W, int H) SizeOf(int depth) => depth >= TallFrom ? (112, 140) : depth >= BigFrom ? (112, 70) : (MapW, MapH);
        public const int LiftX = 3;
        public const int LiftY = 2;
        public const char Bedrock = '#';
        public const char Seal = '=';
        public const char Open = '.';
        public const char Stone = '0';
        public const char Ledger = '*';
        public const char Chest = '$';
        public const char IronChest = '+';
        public const char GildedChest = '^';
        public const char Geode = '%';
        private const char GeodeShell = ':';
        private static readonly (int X, int Y)[] GeodeShape = (
            from y in Enumerable.Range(-2, 5)
            from x in Enumerable.Range(-2, 5)
            where x * x + y * y <= 5
            select (x, y)).ToArray();
        public const char Mimic = '&';
        public const char DiamondCell = '@';
        public const string Diamond = "diamond";
        public const int DiamondFrom = 4;
        public const double DiamondChance = 0.08;
        public const long DiamondPrice = 25_000;
        public const double MotherlodeChance = 0.1;
        public const int DeepFrom = 7;
        public const int MaxFeatKinds = 200;
        public const long MaxFeatStep = 1000;
        public const int MaxAchievements = 300;
        private static readonly Regex FeatKey = new("^[a-zA-Z0-9_-]{1,40}$", RegexOptions.Compiled);
        public const int MaxPotions = 5;
        public const int MaxTorchStock = 100;
        public const long TorchPrice = 10;
        public const string HolyTorch = "holyTorch";
        public const int HolyTorchFrom = 6;
        public const long HolyTorchPrice = 350;
        public const long PotionPrice = 150;
        public const long FireboltPrice = 2000;
        public const long FireballPrice = 500_000;
        public const string Fireball = "fireball";
        public const int WyrmFrom = 9;
        public const double WyrmChance = 0.05;
        public const int LairW = 24;
        public const int LairH = 9;
        public const string BagOfHolding = "bagOfHolding";
        public const int HoldingTier = 11;
        public static long WyrmCoins(int depth) => depth >= MaxDepth ? 12_000_000 : 5_000_000;
        public static bool HasHolding(MiningProfile p) => p.Forged.GetValueOrDefault("satchel") >= HoldingTier || p.Gear.GetValueOrDefault("satchel") >= HoldingTier;
        public const string Bomb = "bomb";
        public const long BombPrice = 2000;
        public const long ChapelBombPrice = 1500;
        public const string BombPouch = "bombPouch";
        public const int BombPouchCap = 100;
        public static readonly Dictionary<string, long> BombPouchOreCost = new() { ["byeshk"] = 100, ["hizagkuur"] = 100 };
        public const int BombRadius = 7;
        public const int DragonFireballCooldownSeconds = 60;
        public const int StarfallCooldownSeconds = 90;
        public const int StarfallRadius = 15;
        private const int BlastResistantOreTier = 8;
        private const int ResistantOreBombHits = 3;
        private const string CrawlingOre = "arandur";
        public const int BombBigBagTier = 7;
        public static int BombCap(MiningProfile p) => p.BombPouch ? BombPouchCap : TierOf(p.Gear, "satchel") >= BombBigBagTier ? 5 : 3;
        public const string Greater = "greater";
        public const long GreaterPotionPrice = 1_200;
        public const string Revive = "revive";
        public const string Recall = "recall";
        public const long RevivePrice = 50_000;
        public const long RecallPrice = 2_500;
        public const int MaxRevives = 3;
        public const int MaxRecalls = 5;
        public const int MaxBlessingMinutes = 30;
        private static readonly string[] BlessingKinds = { "shield", "regen", "glow" };
        private static readonly (int Minutes, long Price)[] BlessingOffers = { (5, 3_000), (15, 10_000), (30, 20_000) };
        public static readonly Dictionary<string, long> ChurchWares = BuildChurch();

        private static Dictionary<string, long> BuildChurch()
        {
            var wares = new Dictionary<string, long>
            {
                [Greater] = GreaterPotionPrice, [Revive] = RevivePrice, [Recall] = RecallPrice,
                [HolyTorch] = HolyTorchPrice, [Bomb] = ChapelBombPrice, [BombPouch] = 5_000,
            };
            foreach (var kind in BlessingKinds)
                foreach (var (minutes, price) in BlessingOffers)
                    wares[$"{kind}-{minutes}"] = price;
            return wares;
        }
        public const int MossMarkup = 2;
        public const long MossFireboltPrice = FireboltPrice * 3 / 4;
        public const double MossBuys = 0.9;
        public const double Overload = 1.5;
        public const string Chart = "chart";
        public const string LampOil = "oil";
        public const long MossCorePrice = 20_000;
        public const int MossCoreFrom = 4;
        public const int MimicFrom = 4;

        public static long MossPrice(int depth, double share) => Nice(45 * Math.Pow(2.56, depth - 1) * share);

        public static readonly House[] Houses =
        {
            new(1, "Driftwood Shed", 0, 0, 0),
            new(2, "Timber Cabin", 3_000, 0, 1),
            new(3, "Stone Cottage", 60_000, 0.10, 1),
            new(4, "Dwarven Longhouse", 1_500_000, 0.20, 2),
            new(5, "Anvilhold Hall", 40_000_000, 0.35, 3),
        };

        public static int MaxHouse => Houses.Length;
        public const int FoxNeeds = 25;
        private const int LandingW = 7;
        private const int MaxLadders = 600;

        public static readonly string[] DepthNames =
        {
            "Shallow Seams", "Old Dwarf Road", "Glimmering Galleries", "Cold Halls", "Fever Vents",
            "Darkfall Shafts", "The Flamewell", "Bonewhite Reach", "Underdark Verge", "Where the Star Fell",
        };

        public static readonly Ore[] Ores = new (string Key, string Name, string Color, string Lore)[]
        {
            ("copper", "Copper", "#c8743a", "Soft, warm ore near the surface. Most delvers earn their first coin selling a pouch of it."),
            ("tin", "Tin", "#a9b0b5", "That dull grey ore goes into bronze. The smiths will buy it by the sack."),
            ("iron", "Iron", "#b08a74", "This is the iron that ends up in spearheads and armour up on the surface."),
            ("silver", "Silver", "#dfe3ea", "Hesk will always buy silver. So will anyone with a werewolf problem."),
            ("gold", "Gold", "#f2c14e", "They say a dragon can smell a gold vein through a mile of rock."),
            ("electrum", "Electrum", "#e3d27f", "Gold and silver occur together in this pale yellow ore."),
            ("coldIron", "Cold Iron", "#6f90ab", "Smiths work it cold. Even a brush against bare cold iron makes the fey recoil."),
            ("platinum", "Platinum", "#5898f2", "Pale blue where it catches the light and heavy in the hand. Rare enough for a king's mint."),
            ("feverIron", "Thermium", "#e0503a", "Warm to the touch, even after a night out of the mine."),
            ("darksteel", "Darksteel", "#7a8296", "The dwarves keep their method to themselves. Their dark iron never rusts."),
            ("hizagkuur", "Hizagkuur", "#c07a3a", "A dwarven bronze that stores lightning. The vein releases a shock when it breaks, so back away or use a bomb."),
            ("byeshk", "Byeshk", "#a46ad6", "Purple ore used against creatures from beyond the stars. Standing near a vein hurts. Break it from a distance with a bomb."),
            ("flametouchedIron", "Scorching Cinder", "#ff8a33", "Still glowing from the heat of the Flamewell. Thora forges it into Cinderite."),
            ("targath", "Targath", "#c9d6e2", "Ask a Mror smith for silver and they'll try to sell you targath instead."),
            ("dlarun", "Dlarun", "#f4eee0", "Bone white and about as light as ash. Working it at the forge takes patience."),
            (CrawlingOre, "Arandur", "#45d08f", "When cracked, this green vein can crawl once into neighboring stone."),
            ("mithral", "Mithral", "#bfe6ff", "As strong as steel at a fraction of the weight. A piece this size is worth a fortune."),
            ("adamantine", "Adamantine", "#d4282f", "About as hard a metal as you'll find anywhere. Set aside a good pick for it."),
            ("khyberDragonshard", "Khyber Dragonshard", "#a8359a", "A dark red crystal found deep underground. Spellcasters use it for binding."),
            ("starmetal", "Starmetal", "#9db6ff", "Metal from a star that fell ages ago. Get close and you can hear a low hum."),
        }.Select((o, i) => new Ore(o.Key, o.Name, o.Color, o.Lore,
            (long)Math.Round(10 * Math.Pow(1.55, i)),
            (long)Math.Round(Math.Pow(1.6, i)),
            i / 2 + 1 >= BlastResistantOreTier ? ResistantOreBombHits : 1,
            o.Key == CrawlingOre)).ToArray();

        public static readonly Slot[] Slots =
        {
            new("pickaxe", "Pickaxe", "Rusty Pickaxe", "Damage to rock and monsters, and how deep you can break through", 1.5),
            new("gauntlets", "Gauntlets", "Bare Knuckles", "Swing speed, and a little armor from tier 2", 1.0),
            new("helm", "Lantern Helm", "Candle Cap", "Light radius and health", 1.0),
            new("charm", "Strike Charm", "Lucky Pebble", "Crit chance, crit damage and luck for rarer ore", 1.0),
            new("satchel", "Satchel", "Torn Sack", "Ore per block and how much you can carry", 1.0),
            new("boots", "Boots", "Worn Shoes", "Dash damage, how far you dash and how fast it recharges", 1.0),
        };

        public const string Boots = "boots";

        private static readonly string?[] SetNames =
            { null, "Copper", "Iron", "Gold", "Cold Iron", "Darksteel", "Byeshk", "Cinderite", "Mithral", "Adamantine", "Starmetal" };

        public static readonly Forge[] Forges =
        {
            new(1, "Fieldstone Forge", 0, null, 0),
            new(2, "Mudbrick Hearth", 0.03, ForgeCost(2, "copper", "tin", "iron"), 100),
            new(3, "Brick Kiln Forge", 0.05, ForgeCost(3, "iron", "silver", "tin"), 300),
            new(4, "Iron-Banded Forge", 0.08, ForgeCost(4, "gold", "electrum", "silver"), 1_000),
            new(5, "Dwarven Bellows Forge", 0.10, ForgeCost(5, "coldIron", "platinum", "gold"), 3_000),
            new(6, "Deepstone Foundry", 0.12, ForgeCost(6, "darksteel", "feverIron", "platinum"), 8_000),
            new(7, "Magma Forge", 0.15, ForgeCost(7, "feverIron", "byeshk", "hizagkuur"), 20_000),
            new(8, "Flamewell Crucible", 0.18, ForgeCost(8, "flametouchedIron", "targath", "byeshk"), 50_000),
            new(9, "Starfall Forge", 0.20, ForgeCost(9, "mithral", "arandur", "dlarun"), 125_000),
            new(10, "Starheart Forge", 0.25, ForgeCost(10, "starmetal", "adamantine", "khyberDragonshard"), 300_000),
        };

        public const int AlloyFrom = 4;
        public const int MaxSmelt = 1000;

        public static readonly Alloy[] Alloys =
        {
            new("rimebronze", "Rimebronze", "#8fb8cc", "Mix cold iron with tin and the finished bar rings like a bell when struck in the cold.", 4,
                new() { ["coldIron"] = 3, ["tin"] = 8 }),
            new("emberbrass", "Emberbrass", "#e8743a", "Copper and Thermium. The bars stay warm long after they come out of the forge.", 5,
                new() { ["feverIron"] = 3, ["copper"] = 8 }),
            new("stormsilver", "Stormsilver", "#a8c0f0", "Hizagkuur holds a charge, and silver carries it. A finished bar hums before a storm.", 6,
                new() { ["hizagkuur"] = 3, ["silver"] = 8 }),
            new("flamegilt", "Flamegilt", "#ffb347", "The smith pours molten gold over Scorching Cinder while it still glows.", 7,
                new() { ["flametouchedIron"] = 3, ["gold"] = 8 }),
            new("wraithplate", "Wraithplate", "#e2dcef", "Bone-white dlarun bound with platinum. A plate of it barely weighs anything in your hand.", 8,
                new() { ["dlarun"] = 3, ["platinum"] = 8 }),
            new("moonsteel", "Moonsteel", "#9fd4ff", "The old recipe calls for mithral, darksteel and plain iron. Fold them a thousand times under a full moon.", 9,
                new() { ["mithral"] = 2, ["darksteel"] = 4, ["iron"] = 8 }),
            new("heavensteel", "Heavensteel", "#c8b8ff", "Smelt starmetal with byeshk, electrum and copper from higher up the shaft, along the path the star fell.", 10,
                new() { ["starmetal"] = 2, ["byeshk"] = 3, ["electrum"] = 5, ["copper"] = 8 }),
        };

        public static Alloy AlloyFor(int tier) => Alloys.First(a => a.Tier == tier);

        private const string DancingSwordPetKey = "beetle"; // Preserve existing ownership and follower selections.
        private const string MossGuardianPetKey = "blinkdog";

        public static readonly Pet[] Pets = new (string Key, string Name)[]
        {
            ("bat", "Cave Bat"), ("moth", "Lantern Moth"), ("toad", "Rock Toad"), ("ferret", "Pocket Ferret"),
            (DancingSwordPetKey, "Dancing Sword"), ("owlbear", "Owlbear Cub"), (MossGuardianPetKey, "Moss Guardian"), ("mimic", "Pocket Mimic"),
            ("wisp", "Crystal Wisp"), ("dragon", "Baby Dragon"),
        }.Select((p, i) =>
        {
            var cost = new Dictionary<string, long>
            {
                [Ores[2 * i + 1].Key] = Nice(Scale(i + 1) * 2),
                [Ores[2 * i].Key] = Nice(Scale(i + 1) * 3),
            };
            if (p.Key == DancingSwordPetKey) cost["platinum"] = 1_000;
            return new Pet(p.Key, p.Name, i + 1, false, cost);
        }).Append(new Pet("fox", "Starfell Fox", 11, true, new Dictionary<string, long>
        {
            ["starmetal"] = Nice(Scale(10) * 8),
            ["khyberDragonshard"] = Nice(Scale(10) * 12),
        })).ToArray();

        public static readonly Depth[] Depths = Enumerable.Range(1, MaxDepth).Select(d => new Depth(
            d, DepthNames[d - 1],
            (long)Math.Round(5 * Math.Pow(2.4, d - 1)),
            (long)Math.Round(40 * Math.Pow(2.4, d - 1)),
            (long)Math.Round(16 * Math.Pow(2.4, d - 1) * (d >= DeepFrom ? 1.6 : 1)),
            (long)Math.Round(4 * Math.Pow(2, d - 1) * (d >= DeepFrom ? 1.4 : 1)),
            (long)Math.Round((2 + d) * (d >= DeepFrom ? 1.5 : 1)))).ToArray();

        private static readonly Dictionary<string, Ore> OreByKey = Ores.ToDictionary(o => o.Key);
        public static Ore OreOf(string key) => OreByKey[key];

        private static double Scale(int tier) => 30 * Math.Pow(1.5, tier - 1);

        private static Dictionary<string, long> ForgeCost(int level, params string[] ores) =>
            ores.ToDictionary(o => o, _ => Nice(Scale(level - 1) * 4));

        public static int TierOf(IReadOnlyDictionary<string, int> gear, string slot) =>
            gear.TryGetValue(slot, out var t) ? Math.Clamp(t, 0, MaxTier) : 0;

        public static Stats StatsFor(IReadOnlyDictionary<string, int> gear)
        {
            int T(string s) => TierOf(gear, s);
            var tiers = Slots.Select(s => T(s.Key)).Distinct().ToList();
            var set = tiers.Count == 1 ? tiers[0] : 0;
            var setArmor = set switch { 2 => 0.15, 8 => 0.20, >= 9 => 0.30, _ => 0 };
            return new Stats(
                Power: (long)Math.Round(3 * Math.Pow(2.4, T("pickaxe")) * (set == 8 ? 1.10 : 1)),
                SwingMs: 650 - 35 * T("gauntlets") - (set == 5 ? 40 : 0),
                Light: Math.Round(2.2 + 0.3 * T("helm") + (set == 1 ? 0.5 : set == 10 ? 1 : 0), 2),
                MaxHp: 20L << T("helm"),
                CritZone: T("charm") == 0 ? 0 : 0.12 + 0.025 * T("charm") + (set == 4 ? 0.05 : 0),
                CritMult: 2 + 0.25 * T("charm"),
                Luck: 0.07 * T("charm") + (set == 3 ? 0.1 : 0),
                Yield: 1 + 0.25 * T("satchel") + (set == 10 ? 0.5 : 0),
                Capacity: (60 + 40 * T("satchel")) * (gear.GetValueOrDefault("satchel") >= HoldingTier ? 2 : 1),
                MaxDepth: Math.Min(MaxDepth, T("pickaxe") + 1),
                Reach: T("pickaxe") >= 6 ? 2 : 1,
                Wide: T("pickaxe") >= 9,
                Vein: T("pickaxe") >= 10,
                Cleave: T("pickaxe") >= 8,
                OreSight: T("helm") >= 7 ? T("helm") - 4 : 0,
                SetBonus: set,
                Armor: setArmor + (T("gauntlets") >= 2 ? 0.01 * T("gauntlets") : 0),
                ChainCrit: T("charm") >= 8,
                DashMult: Math.Round(1 + 0.2 * T(Boots), 2),
                DashTiles: 2 + (T(Boots) >= 4 ? 1 : 0) + (T(Boots) >= 8 ? 1 : 0) + (set == 8 ? 1 : 0),
                DashMs: Math.Max(400, 1200 - 40 * T(Boots) - (set == 5 ? 400 : 0)));
        }

        public static long CritHit(Stats s) => (long)Math.Round(s.Power * s.CritMult);

        public static (int Lo, int Hi) Window(int depth) => (Math.Max(0, 2 * depth - 5), 2 * depth - 1);

        public static List<(Ore Ore, double Chance)> Odds(int depth, double luck)
        {
            var (lo, hi) = Window(depth);
            var b = Math.Max(1.15, 1.9 - luck);
            var weights = Enumerable.Range(lo, hi - lo + 1).Select(i => (Ore: Ores[i], W: Math.Pow(b, hi - i))).ToList();
            var sum = weights.Sum(w => w.W);
            return weights.Select(w => (w.Ore, w.W / sum)).ToList();
        }

        private static int Roll(List<(Ore Ore, double Chance)> odds, Random rng)
        {
            var roll = rng.NextDouble();
            foreach (var (o, chance) in odds)
            {
                if (roll < chance) return Array.IndexOf(Ores, o);
                roll -= chance;
            }
            return Array.IndexOf(Ores, odds[^1].Ore);
        }

        public const string MagmaCore = "magmaCore";
        public const int CoreTier = 7;
        public const int SalamanderDepth = 7;
        public const double CoreChance = 0.5;

        private static readonly Dictionary<string, (int Back, double Share)[]> Recipes = new()
        {
            ["pickaxe"] = new[] { (1, 2.2), (0, 1.0), (2, 1.4) },
            ["gauntlets"] = new[] { (1, 1.6), (2, 2.4), (3, 1.0) },
            ["helm"] = new[] { (0, 1.6), (1, 0.8), (4, 1.8) },
            ["charm"] = new[] { (0, 2.2), (3, 1.0) },
            ["satchel"] = new[] { (2, 2.4), (3, 2.0), (1, 0.6) },
            ["boots"] = new[] { (1, 1.6), (0, 1.2), (2, 1.0) },
        };

        private static readonly Dictionary<string, long> CoreNeeds = new()
        {
            ["pickaxe"] = 6, ["gauntlets"] = 4, ["helm"] = 4, ["charm"] = 5, ["satchel"] = 3, ["boots"] = 4,
        };

        private static readonly Dictionary<string, (int Back, double Share)[]> AlloyMix = new()
        {
            ["pickaxe"] = new[] { (0, 1.0), (1, 0.5) },
            ["gauntlets"] = new[] { (0, 1.0), (2, 0.4) },
            ["helm"] = new[] { (0, 0.8), (1, 0.6) },
            ["charm"] = new[] { (0, 0.9), (3, 0.5) },
            ["satchel"] = new[] { (0, 0.7), (2, 0.7) },
            ["boots"] = new[] { (0, 0.8), (1, 0.3), (3, 0.3) },
        };

        public static Dictionary<string, long> Cost(string slot, int tier)
        {
            var s = Slots.First(x => x.Key == slot);
            var scale = s.CostMult * Scale(tier);
            var cost = new Dictionary<string, long>();
            foreach (var (back, share) in Recipes[slot])
            {
                var i = 2 * tier - 1 - back;
                if (i < 0) continue;
                cost[Ores[i].Key] = cost.GetValueOrDefault(Ores[i].Key) + Nice(scale * share);
            }
            if (tier == CoreTier) cost[MagmaCore] = CoreNeeds[slot];
            foreach (var (back, share) in AlloyMix[slot])
                if (tier - back >= AlloyFrom) cost[AlloyFor(tier - back).Key] = Nice(scale * 0.08 * share);
            return cost;
        }

        public static Dictionary<string, long> Discounted(Dictionary<string, long> cost, int forgeLevel)
        {
            var d = Forges[Math.Clamp(forgeLevel, 1, MaxForge) - 1].Discount;
            return cost.ToDictionary(c => c.Key, c => (long)Math.Ceiling(c.Value * (1 - d)));
        }

        public static string GearName(string slot, int tier)
        {
            var s = Slots.First(x => x.Key == slot);
            return tier <= 0 ? s.Starter : $"{SetNames[tier]} {s.Noun}";
        }

        internal static long Nice(double x)
        {
            if (x < 100) return (long)Math.Round(x);
            var step = Math.Pow(10, Math.Floor(Math.Log10(x)) - 1);
            return (long)(Math.Round(x / step) * step);
        }

        public static char OreChar(int index) => (char)('A' + index);
        public static int OreIndex(char c) => c >= 'A' && c < 'A' + Ores.Length ? c - 'A' : -1;

        public const int OutclassTiers = 3;

        private static bool IsGeode(char cell) => cell is Geode or GeodeShell;

        private static int GeodeCenter(char[] map, int i, int w)
        {
            if (map[i] != GeodeShell) return i;
            foreach (var (dx, dy) in GeodeShape)
            {
                var x = i % w + dx;
                var j = i + dy * w + dx;
                if (x >= 0 && x < w && j >= 0 && j < map.Length && map[j] == Geode) return j;
            }
            return i;
        }

        public static int MinSwings(char cell, int pickTier, int depth) => (cell switch
        {
            Stone => 2,
            Chest or IronChest or Ledger => 4,
            GildedChest or Seal or DiamondCell => 5,
            Geode or GeodeShell => 9,
            _ => 3,
        }) - (pickTier - (depth - 1) >= OutclassTiers ? 1 : 0);

        public static long Dealt(Stats st, int pickTier, char cell, int depth, long swings, long crits)
        {
            var min = MinSwings(cell, pickTier, depth);
            var cap = (HpOf(cell, depth) + min - 1) / min;
            return (swings - crits) * Math.Min(st.Power, cap) + crits * Math.Min(CritHit(st), cap * 2);
        }

        public static long HpOf(char cell, int depth) => cell switch
        {
            Stone => Depths[depth - 1].StoneHp,
            Seal => Depths[depth - 1].SealHp,
            Ledger => Depths[depth - 1].StoneHp * 6,
            Chest => Depths[depth - 1].StoneHp * 3,
            IronChest => Depths[depth - 1].StoneHp * 4,
            GildedChest => Depths[depth - 1].StoneHp * 6,
            Geode or GeodeShell => Depths[depth - 1].StoneHp * 12,
            DiamondCell => Depths[depth - 1].StoneHp * 8,
            _ => OreIndex(cell) is var i and >= 0 ? Ores[i].Hardness : 0,
        };

        public static readonly HashSet<string> Scattered = new() { "hizagkuur", "byeshk" };

        public static (string Map, int? Motherlode) Generate(int depth, double luck, Random rng, bool ledger = false)
        {
            var (W, H) = SizeOf(depth);
            var scale = W * H / (double)(MapW * MapH);
            var m = new char[W * H];
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                    m[y * W + x] = x == 0 || x == W - 1 || y == 0 ? Bedrock
                        : y == H - 1 ? (depth < MaxDepth ? Seal : Bedrock)
                        : Stone;

            void Carve(int x, int y)
            {
                if (x > 0 && x < W - 1 && y > 0 && y < H - 2) m[y * W + x] = Open;
            }

            for (var i = 0; i < (int)Math.Round(16 * scale); i++)
            {
                int x = rng.Next(6, W - 6), y = rng.Next(8, H - 4), dx = rng.Next(2) * 2 - 1, dy = 0;
                for (var len = rng.Next(14, 46); len > 0; len--)
                {
                    Carve(x, y);
                    Carve(x, y - 1);
                    if (rng.NextDouble() < 0.3)
                        (dx, dy) = rng.Next(4) switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
                    x = Math.Clamp(x + dx, 1, W - 2);
                    y = Math.Clamp(y + dy, 2, H - 3);
                }
            }

            var odds = Odds(depth, luck);
            void Vein(char ore, int x, int y, int n)
            {
                for (; n > 0; n--)
                {
                    var k = y * W + x;
                    if (m[k] == Stone) m[k] = ore;
                    x = Math.Clamp(x + rng.Next(-1, 2), 1, W - 2);
                    y = Math.Clamp(y + rng.Next(-1, 2), 5, H - 2);
                }
            }

            for (var i = 0; i < (int)Math.Round(100 * scale); i++)
            {
                var o = Roll(odds, rng);
                int x = rng.Next(1, W - 1), y = rng.Next(5, H - 1);
                if (!Scattered.Contains(Ores[o].Key))
                {
                    Vein(OreChar(o), x, y, rng.Next(2, 7));
                    continue;
                }
                for (var c = 0; c < 3; c++)
                    Vein(OreChar(o), Math.Clamp(x + rng.Next(-5, 6), 1, W - 2), Math.Clamp(y + rng.Next(-4, 5), 5, H - 2), rng.Next(1, 3));
            }

            for (int chests = (int)Math.Round(rng.Next(1, 4) * scale), tries = 0; chests > 0 && tries < 2000; tries++)
            {
                var k = rng.Next(4, H - 3) * W + rng.Next(10, W - 2);
                if (m[k] != Open || m[k + W] == Open) continue;
                var roll = rng.NextDouble();
                m[k] = depth >= MimicFrom && roll < 0.12 ? Mimic : roll < 0.2 ? GildedChest : roll < 0.45 ? IronChest : Chest;
                chests--;
            }

            for (int geodes = (rng.NextDouble() < 0.55 ? 1 : 0) + (rng.NextDouble() < 0.15 ? 1 : 0), tries = 0; geodes > 0 && tries < 500; tries++)
            {
                var k = rng.Next(8, H - 3) * W + rng.Next(10, W - 3);
                if (!GeodeShape.All(o => m[k + o.Y * W + o.X] == Stone)) continue;
                foreach (var (dx, dy) in GeodeShape) m[k + dy * W + dx] = GeodeShell;
                m[k] = Geode;
                geodes--;
            }

            if (depth >= DiamondFrom && rng.NextDouble() < DiamondChance)
                for (var tries = 0; tries < 500; tries++)
                {
                    var k = rng.Next(12, H - 3) * W + rng.Next(10, W - 2);
                    if (m[k] != Stone) continue;
                    m[k] = DiamondCell;
                    break;
                }

            int? motherlode = null;
            if (rng.NextDouble() < MotherlodeChance)
            {
                int cx = rng.Next(14, W - 6), cy = rng.Next(12, H - 6);
                var rich = OreChar(Window(depth).Hi);
                for (var y = cy - 3; y <= cy + 3; y++)
                    for (var x = cx - 4; x <= cx + 4; x++)
                    {
                        var k = y * W + x;
                        if ((x - cx) * (x - cx) / 16.0 + (y - cy) * (y - cy) / 7.0 <= 1 && (m[k] == Stone || OreIndex(m[k]) >= 0)) m[k] = rich;
                    }
                motherlode = cy * W + cx;
            }

            for (var y = 1; y <= LiftY; y++)
                for (var x = 1; x <= LandingW; x++)
                    m[y * W + x] = Open;

            for (var tries = 0; ledger && tries < 500; tries++)
            {
                var k = rng.Next(12, H - 3) * W + rng.Next(14, W - 2);
                if (m[k] != Stone) continue;
                m[k] = Ledger;
                break;
            }
            return (new string(m), motherlode);
        }

        private static bool BordersOpen(char[] m, int i, int w)
        {
            int x = i % w, y = i / w;
            bool Clear(int k) => m[k] == Open || m[k] == Mimic;
            return (x > 0 && Clear(i - 1)) || (x < w - 1 && Clear(i + 1))
                || (y > 0 && Clear(i - w)) || (y < (m.Length / w) - 1 && Clear(i + w));
        }

        public static void StartTrip(MiningProfile p, int depth, Random rng, Dictionary<string, long>? satchel = null)
        {
            var (layout, motherlode) = Generate(depth, StatsFor(p.Gear).Luck, rng, !p.Pages.Contains(depth));
            p.Trip = new MiningTrip
            {
                Depth = depth,
                Map = layout,
                Motherlode = motherlode,
                W = SizeOf(depth).W,
                Satchel = satchel ?? new Dictionary<string, long>(),
            };
            if (depth >= WyrmFrom && rng.NextDouble() < WyrmChance) CarveLair(p.Trip, rng);
            if (depth < 2 || rng.NextDouble() >= 0.35) return;
            var map = p.Trip.Map;
            for (var tries = 0; tries < 2000; tries++)
            {
                var k = rng.Next(3, (map.Length / p.Trip.W) - 3) * p.Trip.W + rng.Next(12, p.Trip.W - 2);
                if (map[k] != Open || map[k - p.Trip.W] != Open || map[k + p.Trip.W] == Open) continue;
                p.Trip.Trader = k;
                return;
            }
        }

        public static void CarveLair(MiningTrip trip, Random rng)
        {
            int W = trip.W, H = trip.Map.Length / trip.W;
            var m = trip.Map.ToCharArray();
            int x0, y0;
            for (var tries = 0; ; tries++)
            {
                if (tries == 20) return;
                x0 = rng.Next(10, W - LairW - 2);
                y0 = rng.Next(10, H - LairH - 4);
                if (Enumerable.Range(y0, LairH).All(y =>
                    Array.IndexOf(m, Geode, y * W + x0, LairW) < 0 &&
                    Array.IndexOf(m, GeodeShell, y * W + x0, LairW) < 0)) break;
            }
            for (var y = y0; y < y0 + LairH; y++)
                for (var x = x0; x < x0 + LairW; x++)
                {
                    var edge = (y == y0 || y == y0 + LairH - 1) && (x < x0 + 3 || x >= x0 + LairW - 3);
                    if (!edge) m[y * W + x] = Open;
                }
            for (var x = x0 - 1; x <= x0 + LairW; x++)
                if (m[(y0 + LairH) * W + x] == Open) m[(y0 + LairH) * W + x] = Stone;
            for (var x = x0 + LairW / 2 - 2; x < x0 + LairW / 2 + 1; x++)
                m[(y0 + LairH) * W + x] = GildedChest;
            trip.Map = new string(m);
            trip.Wyrm = (y0 + LairH - 1) * W + x0 + LairW / 2 - 2;
            if (trip.Motherlode is { } ml && ml % W >= x0 && ml % W < x0 + LairW && ml / W >= y0 && ml / W < y0 + LairH) trip.Motherlode = null;
        }

        public static Dictionary<string, long>? Wares(MiningProfile p)
        {
            if (p.Trip?.Trader == null) return null;
            var trip = p.Trip;
            var wares = new Dictionary<string, long> { ["potion"] = PotionPrice * MossMarkup, ["torch"] = TorchPrice * MossMarkup };
            if (!p.Firebolt) wares["firebolt"] = MossFireboltPrice;
            if (p.Bombs < BombCap(p)) wares[Bomb] = BombPrice;
            if (p.Firebolt && !p.Fireball && trip.Depth == SalamanderDepth) wares[Fireball] = FireballPrice;
            if (!trip.Boons.Contains(Chart)) wares[Chart] = MossPrice(trip.Depth, 1);
            if (!trip.Boons.Contains(LampOil)) wares[LampOil] = MossPrice(trip.Depth, 0.6);
            if (trip.Depth >= MossCoreFrom && !trip.Boons.Contains(MagmaCore)) wares[MagmaCore] = MossCorePrice;
            return wares;
        }

        public static int Belt(MiningProfile p) => MaxPotions + HouseOf(p).Belt;

        public static House HouseOf(MiningProfile p) => Houses[Math.Clamp(p.HouseLevel, 1, MaxHouse) - 1];

        public static long SellPrice(MiningProfile p, string key) =>
            (long)Math.Max(1, Math.Round((key == Diamond ? DiamondPrice : OreOf(key).Value) * (1 + HouseOf(p).SellBonus)));

        public static Dictionary<string, long> Prices(MiningProfile p)
        {
            var prices = Ores.ToDictionary(o => o.Key, o => SellPrice(p, o.Key));
            prices[Diamond] = SellPrice(p, Diamond);
            return prices;
        }

        public static void Trade(MiningProfile p, string item)
        {
            var wares = Wares(p) ?? throw new InvalidOperationException("There's nobody down here to trade with.");
            if (!wares.TryGetValue(item, out var price)) throw new InvalidOperationException("Moss doesn't have that for you.");
            Deliver(p, item, 1, price);
        }

        public static void Buy(MiningProfile p, string item, int count)
        {
            AtCamp(p);
            var price = item switch
            {
                "torch" => TorchPrice,
                "potion" => PotionPrice,
                "firebolt" => FireboltPrice,
                _ => throw new ArgumentException("Hesk doesn't sell that."),
            };
            Deliver(p, item, count, price);
        }

        private static void Deliver(MiningProfile p, string item, int count, long price)
        {
            var boon = item is Chart or LampOil or MagmaCore;
            var room = item switch
            {
                "torch" => MaxTorchStock - p.TorchStock,
                HolyTorch => MaxTorchStock - p.HolyTorchStock,
                "potion" or Greater => Belt(p) - p.Potions - p.GreaterPotions,
                _ when boon => p.Trip?.Boons.Contains(item) == false ? 1 : 0,
                Fireball => p.Firebolt && !p.Fireball ? 1 : 0,
                Bomb => BombCap(p) - p.Bombs,
                _ => p.Firebolt ? 0 : 1,
            };
            if (count < 1 || count > room)
                throw new InvalidOperationException(item switch
                {
                    "torch" => "Your regular torch stack can't hold that many.",
                    HolyTorch => "Your holy torch stack can't hold that many.",
                    "potion" or Greater => "Your belt can't hold that many potions.",
                    _ when boon => "Moss only had the one.",
                    Fireball => p.Fireball ? "You already know Fireball." : "Learn Firebolt first.",
                    Bomb => "Your bomb bag is full.",
                    _ => "You already know Firebolt.",
                });
            PayCoins(p, price * count);
            if (item == "torch") p.TorchStock += count;
            else if (item == HolyTorch) p.HolyTorchStock += count;
            else if (item == "potion") p.Potions += count;
            else if (item == Greater) p.GreaterPotions += count;
            else if (boon)
            {
                p.Trip!.Boons.Add(item);
                if (item == MagmaCore) p.Ores[MagmaCore] = p.Ores.GetValueOrDefault(MagmaCore) + 1;
            }
            else if (item == Fireball) p.Fireball = true;
            else if (item == Bomb) p.Bombs += count;
            else p.Firebolt = true;
        }

        public static void Church(MiningProfile p, string item, DateTime now, int count = 1)
        {
            AtCamp(p);
            if (!ChurchWares.TryGetValue(item, out var price)) throw new ArgumentException("Sister Maren doesn't offer that.");
            if (item == HolyTorch && p.DeepestDepth < HolyTorchFrom)
                throw new InvalidOperationException($"Reach depth {HolyTorchFrom} before buying a holy torch.");
            if (item is HolyTorch or Bomb)
            {
                Deliver(p, item, count, price);
                return;
            }
            if (count != 1) throw new ArgumentException("Buy one at a time.");
            if (item == BombPouch)
            {
                if (p.BombPouch) throw new InvalidOperationException("You already have a bomb pouch.");
                Pay(p, BombPouchOreCost, price);
                p.BombPouch = true;
                return;
            }
            if (item == Greater)
            {
                Deliver(p, item, 1, price);
                return;
            }
            if (item is Revive or Recall)
            {
                var full = item == Revive ? p.Revives >= MaxRevives : p.Recalls >= MaxRecalls;
                if (full) throw new InvalidOperationException("Your scroll case can't hold another.");
                PayCoins(p, price);
                if (item == Revive) p.Revives++;
                else p.Recalls++;
                return;
            }
            var dash = item.LastIndexOf('-');
            var kind = item[..dash];
            var minutes = int.Parse(item[(dash + 1)..]);
            var from = p.Blessings.TryGetValue(kind, out var until) && until > now ? until : now;
            if ((from - now).TotalMinutes + minutes > MaxBlessingMinutes)
                throw new InvalidOperationException($"A blessing can't hold more than {MaxBlessingMinutes} minutes at once.");
            PayCoins(p, price);
            p.Blessings[kind] = from.AddMinutes(minutes);
            AddFeat(p, "chapel");
        }

        public static Dictionary<string, long> BlessingsLeft(MiningProfile p, DateTime now) =>
            p.Blessings.Where(b => b.Value > now).ToDictionary(b => b.Key, b => (long)(b.Value - now).TotalMilliseconds);

        public static void UseRevive(MiningProfile p)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            if (p.Revives <= 0) throw new InvalidOperationException("You have no revive scroll.");
            p.Revives--;
            trip.Hp = StatsFor(p.Gear).MaxHp;
        }

        public static void UseRecall(MiningProfile p)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            if (p.Recalls <= 0) throw new InvalidOperationException("You have no teleport scroll.");
            p.Recalls--;
            AddFeat(p, "recall");
            if (Carried(trip) >= StatsFor(p.Gear).Capacity) AddFeat(p, "fullRecall");
            Bank(p, false);
        }

        private static void PayCoins(MiningProfile p, long amount)
        {
            if (p.Coins < amount) throw new InvalidOperationException("Your coin pouch is too light.");
            p.Coins -= amount;
        }

        public static void Sell(MiningProfile p, string key, long amount)
        {
            AtCamp(p);
            if (!OreByKey.ContainsKey(key) && key != Diamond) throw new ArgumentException("Hesk only buys ore.");
            var have = p.Ores.GetValueOrDefault(key);
            if (amount < 1 || amount > have) throw new InvalidOperationException("You don't have that much of it.");
            p.Ores[key] = have - amount;
            p.Coins += amount * SellPrice(p, key);
        }

        public static void UpgradeHouse(MiningProfile p)
        {
            AtCamp(p);
            if (p.HouseLevel >= MaxHouse) throw new InvalidOperationException("Anvilhold Hall is as grand as the isle allows.");
            PayCoins(p, Houses[p.HouseLevel].Cost);
            p.HouseLevel++;
        }

        public static void Descend(MiningProfile p, int depth, Random rng)
        {
            if (p.Trip != null) throw new InvalidOperationException("You're already down in the mine.");
            if (depth < 1 || depth > p.DeepestDepth) throw new InvalidOperationException("The lift doesn't go that deep yet. Break through the floor first.");
            StartTrip(p, depth, rng);
        }

        private static long Carried(MiningTrip t) => t.Satchel.Values.Sum();

        public static long HardCap(int capacity) => (long)(capacity * Overload);

        private static void Reward(MiningProfile p, Dictionary<string, long> drops, string ore, long amount)
        {
            var t = p.Trip!;
            var room = Math.Max(0, StatsFor(p.Gear).Capacity - Carried(t));
            var n = Math.Min(amount, room);
            if (n > 0)
            {
                t.Satchel[ore] = t.Satchel.GetValueOrDefault(ore) + n;
                drops[ore] = drops.GetValueOrDefault(ore) + n;
            }
            if (amount > n) t.Pile[ore] = t.Pile.GetValueOrDefault(ore) + amount - n;
        }

        public static void TakePile(MiningProfile p, Dictionary<string, long> take)
        {
            var t = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            foreach (var (key, n) in take)
                if (n < 0 || n > t.Pile.GetValueOrDefault(key))
                    throw new InvalidOperationException("That isn't in the pile.");
            var want = take.Values.Sum();
            if (Carried(t) + want > HardCap(StatsFor(p.Gear).Capacity))
                throw new InvalidOperationException("You can't carry that much, even overloaded.");
            foreach (var (key, n) in take)
            {
                if (n == 0) continue;
                t.Satchel[key] = t.Satchel.GetValueOrDefault(key) + n;
                var left = t.Pile[key] - n;
                if (left > 0) t.Pile[key] = left;
                else t.Pile.Remove(key);
            }
        }

        public static long MossSellPrice(MiningProfile p, string key) => (long)Math.Max(1, Math.Floor(SellPrice(p, key) * MossBuys));

        public static void MossSell(MiningProfile p, string key, long amount)
        {
            if (Wares(p) == null) throw new InvalidOperationException("There's nobody down here to trade with.");
            if (!OreByKey.ContainsKey(key)) throw new ArgumentException("Moss only buys ore.");
            Unpack(p, key, amount);
            p.Coins += amount * MossSellPrice(p, key);
        }

        public static void Drop(MiningProfile p, string key, long amount)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            Unpack(p, key, amount);
            trip.Pile[key] = trip.Pile.GetValueOrDefault(key) + amount;
        }

        private static void Unpack(MiningProfile p, string key, long amount)
        {
            var satchel = p.Trip?.Satchel ?? throw new InvalidOperationException("You're not in the mine.");
            var have = satchel.GetValueOrDefault(key);
            if (amount < 1 || amount > have) throw new InvalidOperationException("You aren't carrying that much of it.");
            if (have == amount) satchel.Remove(key);
            else satchel[key] = have - amount;
        }

        private static long Stash(MiningProfile p, Dictionary<string, long> drops, string ore, long amount)
        {
            var t = p.Trip!;
            var room = Math.Max(0, HardCap(StatsFor(p.Gear).Capacity) - Carried(t));
            var n = Math.Min(amount, room);
            if (n <= 0) return 0;
            t.Satchel[ore] = t.Satchel.GetValueOrDefault(ore) + n;
            drops[ore] = drops.GetValueOrDefault(ore) + n;
            return n;
        }

        public static DigOutcome Dig(MiningProfile p, IReadOnlyList<Break> breaks, IReadOnlyList<int> ladders, IReadOnlyList<int> torches, int kills, IReadOnlyList<int> mimics, int drank, DateTime now, Random rng, int salamanders = 0, IReadOnlyList<Blast>? blasts = null, int drankGreater = 0, bool wyrm = false, IReadOnlyList<int>? holyTorches = null, IReadOnlyList<Blast>? dragonFireballs = null, IReadOnlyList<Blast>? starfallMeteors = null)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            var st = StatsFor(p.Gear);
            var bonusOre = p.Blessings.GetValueOrDefault(MiningChristmas.Blessing) > now ? 1 : 0;
            p.Tokens = Math.Min(Burst, p.Tokens + Math.Max(0, (now - p.TokensAt).TotalMilliseconds) / st.SwingMs);
            p.TokensAt = now;
            var depth = Depths[trip.Depth - 1];
            var m = trip.Map.ToCharArray();
            var drops = new Dictionary<string, long>();
            var minedOre = new Dictionary<string, long>();
            var finds = new List<LootFind>();
            var diamonds = 0;
            var resync = false;
            var area = 1.0 + (st.Wide ? 3 : 0) + (st.Vein ? 3 : 0) + (st.ChainCrit ? 1 : 0);
            var pickTier = TierOf(p.Gear, "pickaxe");
            var dragonFireballAccepted = false;
            var requestedDragonFireballs = dragonFireballs ?? Array.Empty<Blast>();
            var starfallAccepted = false;
            var requestedStarfallMeteors = starfallMeteors ?? Array.Empty<Blast>();
            if (requestedDragonFireballs.Count == 1)
            {
                var blast = requestedDragonFireballs[0];
                var playerCell = trip.Pos ?? -1;
                dragonFireballAccepted = blast.I >= 0 && blast.I < m.Length && p.Pet == "dragon" && p.Pets.Contains("dragon")
                    && now >= (p.DragonFireballReadyAt ?? DateTime.MinValue)
                    && (playerCell < 0 || (Math.Abs(blast.I % trip.W - playerCell % trip.W) <= 24
                        && Math.Abs(blast.I / trip.W - playerCell / trip.W) <= 16));
                if (dragonFireballAccepted) p.DragonFireballReadyAt = now.AddSeconds(DragonFireballCooldownSeconds);
                else resync = true;
            }
            else if (requestedDragonFireballs.Count > 1) resync = true;
            if (requestedStarfallMeteors.Count == 1)
            {
                var meteor = requestedStarfallMeteors[0];
                var playerCell = trip.Pos ?? -1;
                starfallAccepted = meteor.I >= 0 && meteor.I < m.Length && p.Pet == "fox" && p.Pets.Contains("fox")
                    && now >= (p.StarfallReadyAt ?? DateTime.MinValue)
                    && (playerCell < 0 || (Math.Abs(meteor.I % trip.W - playerCell % trip.W) <= 24
                        && Math.Abs(meteor.I / trip.W - playerCell / trip.W) <= 16));
                if (starfallAccepted) p.StarfallReadyAt = now.AddSeconds(StarfallCooldownSeconds);
                else resync = true;
            }
            else if (requestedStarfallMeteors.Count > 1) resync = true;

            int PlaceTorches(IReadOnlyList<int> placements, List<int> placed, List<int> other, int stock)
            {
                foreach (var i in placements)
                {
                    if (placed.Contains(i)) continue;
                    if (i < 0 || i >= m.Length || m[i] != Open || stock <= 0 || other.Contains(i))
                    {
                        resync = true;
                        continue;
                    }
                    placed.Add(i);
                    stock--;
                }
                return stock;
            }

            void SaveTorches()
            {
                p.TorchStock = PlaceTorches(torches, trip.Torches, trip.HolyTorches, p.TorchStock);
                if (holyTorches != null)
                    p.HolyTorchStock = PlaceTorches(holyTorches, trip.HolyTorches, trip.Torches, p.HolyTorchStock);
            }

            void Smash(int i)
            {
                i = GeodeCenter(m, i, trip.W);
                var cell = m[i];
                m[i] = Open;
                trip.OreBlasts.Remove(i);
                trip.CrawledVeins.Remove(i);
                if (IsGeode(cell))
                {
                    if (cell == Geode)
                        foreach (var (dx, dy) in GeodeShape)
                        {
                            var x = i % trip.W + dx;
                            var j = i + dy * trip.W + dx;
                            if (x >= 0 && x < trip.W && j >= 0 && j < m.Length && m[j] == GeodeShell) m[j] = Open;
                        }
                    Loot(p, drops, finds, i, trip.Depth, st.Luck + 0.5, 7, depth.KillLoot * 2, rng);
                }
                if (cell == Ledger && !p.Pages.Contains(trip.Depth)) p.Pages.Add(trip.Depth);
                if (cell == DiamondCell)
                {
                    p.Ores[Diamond] = p.Ores.GetValueOrDefault(Diamond) + 1;
                    p.Mined[Diamond] = p.Mined.GetValueOrDefault(Diamond) + 1;
                    diamonds++;
                }
                if (cell == Chest) Loot(p, drops, finds, i, trip.Depth, st.Luck + 0.25, 3, depth.KillLoot * 2, rng);
                if (cell == IronChest) Loot(p, drops, finds, i, trip.Depth, st.Luck + 0.4, 4, depth.KillLoot * 3, rng);
                if (cell == GildedChest) Loot(p, drops, finds, i, trip.Depth, st.Luck + 0.7, 5, depth.KillLoot * 4, rng);
                var ore = OreIndex(cell);
                if (ore < 0) return;
                p.NodesBroken++;
                var amount = (long)Math.Floor(st.Yield) + (rng.NextDouble() < st.Yield % 1 ? 1 : 0) + (p.Pet == "ferret" ? 1 : 0) + bonusOre;
                var key = Ores[ore].Key;
                var collected = Stash(p, drops, key, amount);
                if (collected > 0) minedOre[key] = minedOre.GetValueOrDefault(key) + collected;
            }

            bool Detonate(int at)
            {
                foreach (var blast in blasts ?? Array.Empty<Blast>())
                {
                    if (Math.Clamp(blast.After, 0, breaks.Count) != at) continue;
                    if (blast.I < 0 || blast.I >= m.Length || m[blast.I] != Open || p.Bombs <= 0) return false;
                    p.Bombs--;
                    int cx = blast.I % trip.W, cy = blast.I / trip.W;
                    for (var dy = -BombRadius; dy <= BombRadius; dy++)
                        for (var dx = -BombRadius; dx <= BombRadius; dx++)
                        {
                            int x = cx + dx, y = cy + dy;
                            if (dx * dx + dy * dy > BombRadius * BombRadius || x < 0 || x >= trip.W || y < 0 || y * trip.W + x >= m.Length) continue;
                            var i = y * trip.W + x;
                            var cell = m[i];
                            if (cell is Open or Bedrock or Seal or Mimic) continue;
                            if (OreIndex(cell) is var ore and >= 0)
                            {
                                var hits = trip.OreBlasts.GetValueOrDefault(i) + 1;
                                if (hits < Ores[ore].BombHits)
                                {
                                    trip.OreBlasts[i] = hits;
                                    continue;
                                }
                            }
                            Smash(i);
                        }
                }
                foreach (var blast in requestedDragonFireballs)
                {
                    if (!dragonFireballAccepted || Math.Clamp(blast.After, 0, breaks.Count) != at) continue;
                    var cx = blast.I % trip.W;
                    var cy = blast.I / trip.W;
                    for (var dy = -BombRadius; dy <= BombRadius; dy++)
                        for (var dx = -BombRadius; dx <= BombRadius; dx++)
                        {
                            var x = cx + dx;
                            var y = cy + dy;
                            if (dx * dx + dy * dy > BombRadius * BombRadius || x < 0 || x >= trip.W || y < 0 || y * trip.W + x >= m.Length) continue;
                            var i = y * trip.W + x;
                            if (m[i] == Stone || OreIndex(m[i]) >= 0) Smash(i);
                        }
                }
                foreach (var meteor in requestedStarfallMeteors)
                {
                    if (!starfallAccepted || Math.Clamp(meteor.After, 0, breaks.Count) != at) continue;
                    var cx = meteor.I % trip.W;
                    var cy = meteor.I / trip.W;
                    for (var dy = -StarfallRadius; dy <= StarfallRadius; dy++)
                        for (var dx = -StarfallRadius; dx <= StarfallRadius; dx++)
                        {
                            var x = cx + dx;
                            var y = cy + dy;
                            if (dx * dx + dy * dy > StarfallRadius * StarfallRadius || x < 0 || x >= trip.W || y < 0 || y * trip.W + x >= m.Length) continue;
                            var i = y * trip.W + x;
                            if (m[i] == Stone || OreIndex(m[i]) >= 0) Smash(i);
                        }
                }
                return true;
            }

            for (var k = 0; k <= breaks.Count; k++)
            {
                if (!Detonate(k))
                {
                    resync = true;
                    break;
                }
                if (k == breaks.Count) break;
                var b = breaks[k];
                var ok = b.I >= 0 && b.I < m.Length && b.S >= 1 && b.C >= 0 && b.C <= b.S && (b.C == 0 || st.CritZone > 0);
                var cell = ok ? m[b.I] : Bedrock;
                var cost = b.S / (IsGeode(cell) ? 1 : area);
                ok = ok && cost <= p.Tokens && cell != Bedrock && cell != Open && cell != Mimic && BordersOpen(m, b.I, trip.W);
                var dealt = ok ? Dealt(st, pickTier, cell, trip.Depth, b.S, b.C) : 0;
                if (b.CrawlTo is { } to)
                {
                    var ore = OreIndex(cell);
                    if (!ok || to < 0 || to >= m.Length || m[to] != Stone || trip.CrawledVeins.Contains(b.I)
                        || ore < 0 || !Ores[ore].Crawls
                        || Math.Abs(to % trip.W - b.I % trip.W) + Math.Abs(to / trip.W - b.I / trip.W) != 1
                        || dealt * 2 < HpOf(cell, trip.Depth))
                    {
                        resync = true;
                        break;
                    }
                    (m[b.I], m[to]) = (m[to], m[b.I]);
                    trip.CrawledVeins.Add(to);
                    if (trip.OreBlasts.Remove(b.I, out var hits)) trip.OreBlasts[to] = hits;
                    // These strikes travel with the vein and are counted when it breaks.
                    continue;
                }
                ok = ok && dealt >= HpOf(cell, trip.Depth) && (cell != Seal || pickTier >= trip.Depth);
                if (!ok)
                {
                    resync = true;
                    break;
                }
                p.Tokens -= cost;
                p.Swings += b.S;
                p.Crits += b.C;

                if (cell == Seal)
                {
                    SaveTorches();
                    p.DeepestDepth = Math.Max(p.DeepestDepth, trip.Depth + 1);
                    StartTrip(p, trip.Depth + 1, rng, trip.Satchel);
                    return new DigOutcome(drops, minedOre, false, true, Loot: finds, Diamonds: diamonds);
                }
                Smash(b.I);
            }
            foreach (var i in mimics.Distinct())
            {
                if (i < 0 || i >= m.Length || m[i] != Mimic) continue;
                m[i] = Open;
                p.Kills++;
                Loot(p, drops, finds, i, trip.Depth, st.Luck + 0.6, 6, depth.KillLoot * 3, rng);
            }
            p.Potions -= Math.Clamp(drank, 0, p.Potions);
            p.GreaterPotions -= Math.Clamp(drankGreater, 0, p.GreaterPotions);
            trip.Map = new string(m);

            foreach (var i in ladders)
                if (i >= 0 && i < m.Length && m[i] == Open && trip.Ladders.Count < MaxLadders && !trip.Ladders.Contains(i)) trip.Ladders.Add(i);
            SaveTorches();

            p.KillTokens = Math.Min(KillBurst, p.KillTokens + Math.Max(0, (now - p.KillTokensAt).TotalSeconds) / KillEverySeconds);
            p.KillTokensAt = now;
            var slain = Math.Clamp(kills, 0, (int)Math.Floor(p.KillTokens));
            p.KillTokens -= slain;
            p.Kills += slain;
            var odds = Odds(trip.Depth, st.Luck);
            for (var k = 0; k < slain; k++)
                Reward(p, drops, Ores[Roll(odds, rng)].Key, depth.KillLoot * (p.Pet == "mimic" ? 2 : 1));

            long wyrmCoins = 0;
            var bag = false;
            if (wyrm && trip.Wyrm != null)
            {
                trip.Wyrm = null;
                wyrmCoins = WyrmCoins(trip.Depth);
                p.Coins += wyrmCoins;
                p.Kills++;
                bag = p.WyrmKills == 0 && !HasHolding(p) && p.Ores.GetValueOrDefault(BagOfHolding) == 0;
                if (bag) p.Ores[BagOfHolding] = 1;
                p.WyrmKills++;
                if (trip.Depth == MaxDepth) AddFeat(p, "wyrmDeep");
            }

            var cores = 0;
            if (trip.Depth >= SalamanderDepth && trip.Depth <= SalamanderDepth + 1)
                for (var k = Math.Clamp(salamanders, 0, slain); k > 0; k--)
                    if (rng.NextDouble() < CoreChance) cores++;
            if (cores > 0) p.Ores[MagmaCore] = p.Ores.GetValueOrDefault(MagmaCore) + cores;

            return new DigOutcome(drops, minedOre, resync, false, cores, finds, diamonds, wyrmCoins, bag);
        }

        private static void Loot(MiningProfile p, Dictionary<string, long> drops, List<LootFind> finds, int cell, int depth, double luck, int rolls, long each, Random rng)
        {
            var odds = Odds(depth, luck);
            var got = new Dictionary<string, long>();
            for (var k = 0; k < rolls; k++)
            {
                var key = Ores[Roll(odds, rng)].Key;
                got[key] = got.GetValueOrDefault(key) + each;
                Reward(p, drops, key, each);
            }
            finds.Add(new LootFind(cell, got));
        }

        public static void Vitals(MiningProfile p, double? hp, int? pos)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            if (hp is { } h && double.IsFinite(h)) trip.Hp = Math.Clamp(h, 0, StatsFor(p.Gear).MaxHp);
            if (pos is { } i && i >= 0 && i < trip.Map.Length && trip.Map[i] == Open) trip.Pos = i;
        }

        public static void Bank(MiningProfile p, bool fainted)
        {
            var trip = p.Trip ?? throw new InvalidOperationException("You're not in the mine.");
            foreach (var (key, carried) in trip.Satchel)
            {
                var n = fainted ? carried / 2 : carried;
                if (n <= 0) continue;
                p.Ores[key] = p.Ores.GetValueOrDefault(key) + n;
                p.Mined[key] = p.Mined.GetValueOrDefault(key) + n;
                p.Renown += n * OreOf(key).Value;
            }
            p.Trip = null;
        }

        internal static void AtCamp(MiningProfile p)
        {
            if (p.Trip != null) throw new InvalidOperationException("Ride the lift back to camp first.");
        }

        internal static void Pay(MiningProfile p, Dictionary<string, long> cost, long coins = 0)
        {
            if (cost.Any(c => p.Ores.GetValueOrDefault(c.Key) < c.Value)) throw new InvalidOperationException("Not enough ore.");
            if (coins > 0) PayCoins(p, coins);
            foreach (var (key, amount) in cost) p.Ores[key] -= amount;
        }

        public static void Craft(MiningProfile p, string slot)
        {
            AtCamp(p);
            if (Slots.All(s => s.Key != slot)) throw new ArgumentException("Unknown gear slot.");
            if (slot == "satchel" && Best(p, slot) == MaxTier && !HasHolding(p) && p.Ores.GetValueOrDefault(BagOfHolding) > 0)
            {
                p.Ores[BagOfHolding]--;
                p.Forged[slot] = HoldingTier;
                p.Gear[slot] = HoldingTier;
                return;
            }
            var next = Best(p, slot) + 1;
            if (next > MaxTier) throw new InvalidOperationException("That piece is already as good as it gets.");
            if (next > Forges[p.ForgeLevel - 1].MaxTier) throw new InvalidOperationException("Thora can't work that metal until the forge burns hotter. Rebuild it first.");
            Pay(p, Discounted(Cost(slot, next), p.ForgeLevel));
            p.Forged[slot] = next;
            p.Gear[slot] = next;
        }

        public static void Smelt(MiningProfile p, string key, int count)
        {
            AtCamp(p);
            var alloy = Alloys.FirstOrDefault(a => a.Key == key) ?? throw new ArgumentException("The forge doesn't know that alloy.");
            if (count < 1 || count > MaxSmelt) throw new InvalidOperationException($"Smelt between 1 and {MaxSmelt} bars at a time.");
            if (alloy.Tier > Forges[p.ForgeLevel - 1].MaxTier) throw new InvalidOperationException($"Your forge doesn't burn hot enough for {alloy.Name}. Rebuild it first.");
            Pay(p, alloy.Recipe.ToDictionary(r => r.Key, r => r.Value * count));
            p.Ores[key] = p.Ores.GetValueOrDefault(key) + count;
            AddFeat(p, "smelted", count);
        }

        public static int Best(MiningProfile p, string slot) => Math.Max(TierOf(p.Forged, slot), TierOf(p.Gear, slot));

        public static Dictionary<string, int> BestGear(MiningProfile p) =>
            Slots.ToDictionary(s => s.Key, s => s.Key == "satchel" && HasHolding(p) ? HoldingTier : Best(p, s.Key));

        public static void Equip(MiningProfile p, string slot, int tier)
        {
            AtCamp(p);
            if (Slots.All(s => s.Key != slot)) throw new ArgumentException("Unknown gear slot.");
            var holding = slot == "satchel" && HasHolding(p);
            if (tier < 0 || (tier > Best(p, slot) && !(holding && tier == HoldingTier))) throw new InvalidOperationException("You haven't forged that one.");
            p.Forged[slot] = holding ? HoldingTier : Best(p, slot);
            p.Gear[slot] = tier;
        }

        public const int ForgeGen = 1;

        public static void MigrateForge(MiningProfile p)
        {
            if (p.ForgeGen >= ForgeGen) return;
            p.ForgeLevel = Math.Clamp(2 * p.ForgeLevel - 1, 1, MaxForge);
            p.ForgeGen = ForgeGen;
        }

        public static void UpgradeForge(MiningProfile p)
        {
            AtCamp(p);
            if (p.ForgeLevel >= MaxForge) throw new InvalidOperationException("The Starheart Forge is as hot as fire gets.");
            var next = Forges[p.ForgeLevel];
            Pay(p, next.Cost!, next.CoinCost);
            p.ForgeLevel++;
        }

        public static void RecordFeats(MiningProfile p, IReadOnlyDictionary<string, long>? counts, IReadOnlyList<string>? unlocked)
        {
            foreach (var (key, n) in counts ?? new Dictionary<string, long>())
            {
                if (n <= 0 || !FeatKey.IsMatch(key)) continue;
                AddFeat(p, key, Math.Min(n, MaxFeatStep));
            }
            foreach (var id in unlocked ?? Array.Empty<string>())
                if (FeatKey.IsMatch(id) && !p.Achievements.Contains(id) && p.Achievements.Count < MaxAchievements)
                    p.Achievements.Add(id);
        }

        internal static void AddFeat(MiningProfile p, string key, long count = 1)
        {
            if (p.Feats.TryGetValue(key, out var previous) || p.Feats.Count < MaxFeatKinds)
                p.Feats[key] = previous + count;
        }

        public static bool FoxRevealed(MiningProfile p) =>
            p.DeepestDepth >= MaxDepth && p.Mined.GetValueOrDefault("khyberDragonshard") >= FoxNeeds && p.Mined.GetValueOrDefault("starmetal") >= FoxNeeds;

        public static void BuyPet(MiningProfile p, string key)
        {
            AtCamp(p);
            var pet = Pets.FirstOrDefault(x => x.Key == key) ?? throw new ArgumentException("Pip doesn't sell that.");
            if (p.Pets.Contains(key)) throw new InvalidOperationException("You already have that one.");
            if (pet.Mythic && !FoxRevealed(p)) throw new InvalidOperationException("Pip doesn't sell that.");
            Pay(p, pet.Cost);
            p.Pets.Add(key);
            p.Pet = key;
        }

        public static void Follow(MiningProfile p, string? key)
        {
            AtCamp(p);
            if (key != null && !p.Pets.Contains(key)) throw new InvalidOperationException("That pet isn't yours.");
            p.Pet = key;
        }
    }
}
