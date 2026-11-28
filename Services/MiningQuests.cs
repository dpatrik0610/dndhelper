using dndhelper.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace dndhelper.Services
{
    public static class MiningQuests
    {
        public const int MaxActive = 3;
        public const string Ore = "ore";
        public const string Alloy = "alloy";
        public const string Kill = "kill";

        private const int BoardVersion = 2;
        private const double HardDiamondChance = 0.25;

        private sealed record Rank(string Key, int Ores, int Alloys, int KillLo, int KillHi, int BarLo, int BarHi, double Share, double Pay, int Minutes, int Cooldown);

        private static readonly Rank Easy = new("easy", 1, 1, 5, 8, 1, 2, 0.3, 3, 5, 30);
        private static readonly Rank Medium = new("medium", 2, 1, 10, 14, 2, 4, 0.5, 3.5, 10, 30);
        private static readonly Rank Hard = new("hard", 3, 2, 20, 28, 4, 7, 1.1, 4.5, 30, 120);
        private static readonly Rank[] Board = { Easy, Easy, Easy, Medium, Medium, Hard };

        private static readonly Dictionary<string, (string Title, string Line)[]> Pitches = new()
        {
            ["easy"] = new[]
            {
                ("Patch the Hull", "Barnacles chewed a hole in her belly. Bring me metal and clear the vermin off the seam while you're at it."),
                ("Galley Stores", "The cook wants new pots, the crew wants the rats gone. I want both before the tide turns."),
                ("Rivets and Rigging", "Every rope needs an eye and every eye needs a ring. Fetch the ore, and thin out whatever's nesting down there."),
                ("Cannon Shot", "Shot doesn't cast itself. Bring the metal, and make the deep a little quieter."),
                ("Ballast", "She rides too high. Heavy ore in the hold fixes that, and a few dead beasts make the crew sleep easier."),
            },
            ["medium"] = new[]
            {
                ("New Anchor Chain", "The old chain snapped off Stormreach. A dragon's ship doesn't drift. Bring me enough for a new one."),
                ("A Cargo for Sharn", "A tower lord in Sharn pays double for honest ore. You dig, I sail, we both get fat."),
                ("Bounty Below", "Something down there keeps eating my hired diggers. Thin them out and bring back what they were digging."),
                ("Armour the Prow", "Pirates off the Lhazaar coast ram first and ask later. Plate my prow and I'll pay like a prince."),
            },
            ["hard"] = new[]
            {
                ("The Captain's Commission", "This one's for the Admiralty, delver. Big order, short fuse, and a reward to match."),
                ("Morg's Grand Venture", "I'm outfitting a run to Xen'drik. I need a mountain of metal and a mine that's stopped biting back."),
                ("A Hold Full of Glory", "Fill my hold, clear the depth, and the song they sing about this voyage will have your name in it."),
            },
        };

        private static int Level(MiningProfile p) => Math.Clamp(p.DeepestDepth, 1, MiningRules.MaxDepth);

        private static string BoardKey(MiningProfile p) => $"{BoardVersion}:{Level(p)}:{p.ForgeLevel}";

        public static IEnumerable<MiningRules.Alloy> AlloysFor(MiningProfile p)
        {
            var level = Level(p);
            if (level < MiningRules.AlloyFrom) return Array.Empty<MiningRules.Alloy>();
            var hi = MiningRules.Window(level).Hi;
            var maxTier = MiningRules.Forges[Math.Clamp(p.ForgeLevel, 1, MiningRules.MaxForge) - 1].MaxTier;
            return MiningRules.Alloys.Where(a => a.Tier <= maxTier && a.Recipe.Keys.All(k => Array.FindIndex(MiningRules.Ores, o => o.Key == k) <= hi));
        }

        private static int FloorFor(Rank rank, int level, Random rng) =>
            rank == Hard ? level
            : rank == Medium ? rng.Next(Math.Max(1, level - 1), level + 1)
            : rng.Next(Math.Max(1, level - 2), Math.Max(1, level - 1) + 1);

        private static List<T> Pick<T>(IEnumerable<T> from, int n, Random rng) => from.OrderBy(_ => rng.Next()).Take(n).ToList();

        private static MiningQuest Make(MiningProfile p, Rank rank, Random rng, DateTime? opens = null)
        {
            var level = Level(p);
            var depth = FloorFor(rank, level, rng);
            var cap = MiningRules.StatsFor(p.Gear).Capacity;
            var odds = MiningRules.Odds(depth, 0);
            var needs = new List<MiningQuestNeed>();
            double worth = 0;

            foreach (var (ore, chance) in Pick(odds, rank.Ores, rng).OrderBy(o => o.Ore.Value))
            {
                var n = Math.Max(3, MiningRules.Nice(cap * chance * rank.Share));
                needs.Add(new MiningQuestNeed { Kind = Ore, Key = ore.Key, Count = n });
                worth += n * MiningRules.SellPrice(p, ore.Key);
            }

            foreach (var alloy in Pick(AlloysFor(p), rank.Alloys, rng).OrderBy(a => a.Tier))
            {
                var n = rng.Next(rank.BarLo, rank.BarHi + 1);
                needs.Add(new MiningQuestNeed { Kind = Alloy, Key = alloy.Key, Count = n });
                worth += n * alloy.Recipe.Sum(r => r.Value * MiningRules.SellPrice(p, r.Key));
            }

            var kills = rng.Next(rank.KillLo, rank.KillHi + 1) + depth / 3;
            needs.Add(new MiningQuestNeed { Kind = Kill, Key = "monster", Count = kills });
            worth += kills * MiningRules.Depths[depth - 1].KillLoot * odds.Sum(o => o.Chance * MiningRules.SellPrice(p, o.Ore.Key));

            var prize = MiningRules.Ores[MiningRules.Window(rank == Hard ? Math.Min(MiningRules.MaxDepth, depth + 1) : depth).Hi];
            var reward = new Dictionary<string, long> { [prize.Key] = Math.Max(3, MiningRules.Nice(cap * 0.12 * rank.Share)) };
            if (rank == Hard && depth >= MiningRules.DiamondFrom && rng.NextDouble() < HardDiamondChance)
                reward[MiningRules.Diamond] = 1;
            if (rank != Easy && depth >= MiningRules.SalamanderDepth) reward[MiningRules.MagmaCore] = rank == Hard ? 3 : 1;

            var (title, line) = Pitches[rank.Key][rng.Next(Pitches[rank.Key].Length)];
            return new MiningQuest
            {
                Id = Guid.NewGuid().ToString("N")[..10],
                Rank = rank.Key,
                Title = title,
                Line = line,
                Depth = depth,
                Needs = needs,
                Coins = Math.Max(150L * depth * (Array.IndexOf(Board, rank) + 1), MiningRules.Nice(worth * rank.Pay)),
                Reward = reward,
                Minutes = rank.Minutes,
                Opens = opens,
            };
        }

        private static Rank RankOf(MiningQuest q) => Board.First(r => r.Key == q.Rank);

        private static void Refill(MiningProfile p, MiningQuest q, DateTime now, Random rng)
        {
            var rank = RankOf(q);
            p.Quests[p.Quests.IndexOf(q)] = Make(p, rank, rng, now.AddMinutes(rank.Cooldown));
        }

        public static bool Tend(MiningProfile p, DateTime now, Random rng)
        {
            if (p.Quests.Count != Board.Length || p.Quests.Any(q => Board.All(r => r.Key != q.Rank)))
            {
                p.Quests = Board.Select(r => Make(p, r, rng)).ToList();
                p.QuestBoard = BoardKey(p);
                return true;
            }
            var changed = false;
            var reroll = p.QuestBoard != BoardKey(p);
            for (var i = 0; i < p.Quests.Count; i++)
            {
                var q = p.Quests[i];
                if (q.Due is { } due ? due > now : !reroll && q.Minutes == RankOf(q).Minutes) continue;
                if (q.Due != null) Refill(p, q, now, rng);
                else p.Quests[i] = Make(p, RankOf(q), rng, q.Opens);
                changed = true;
            }
            if (reroll) p.QuestBoard = BoardKey(p);
            return changed || reroll;
        }

        private static MiningQuest Find(MiningProfile p, string id) =>
            p.Quests.FirstOrDefault(q => q.Id == id) ?? throw new InvalidOperationException("Captain Morg has no such job on the board.");

        public static void Accept(MiningProfile p, string id, DateTime now)
        {
            MiningRules.AtCamp(p);
            var q = Find(p, id);
            if (q.Due != null) throw new InvalidOperationException("You already took that job.");
            if (q.Opens > now) throw new InvalidOperationException("Morg hasn't posted that job yet.");
            if (p.Quests.Count(x => x.Due != null) >= MaxActive)
                throw new InvalidOperationException($"\"Finish what you've got first.\" Morg won't give you more than {MaxActive} jobs at once.");
            foreach (var n in q.Needs) n.Done = 0;
            q.Due = now.AddMinutes(q.Minutes);
        }

        public static void Abandon(MiningProfile p, string id, DateTime now, Random rng)
        {
            var q = Find(p, id);
            if (q.Due == null) throw new InvalidOperationException("You haven't taken that job.");
            Refill(p, q, now, rng);
        }

        public static void TurnIn(MiningProfile p, string id, DateTime now, Random rng)
        {
            MiningRules.AtCamp(p);
            var q = Find(p, id);
            if (q.Due == null) throw new InvalidOperationException("You haven't taken that job.");
            if (q.Needs.Any(n => n.Done < n.Count)) throw new InvalidOperationException("The job isn't done yet.");
            var hand = q.Needs.Where(n => n.Kind != Kill).ToDictionary(n => n.Key, n => n.Count);
            if (hand.Any(c => p.Ores.GetValueOrDefault(c.Key) < c.Value))
                throw new InvalidOperationException("Your pouch is short. Morg wants the goods in hand.");
            MiningRules.Pay(p, hand);
            p.Coins += q.Coins;
            foreach (var (key, n) in q.Reward) p.Ores[key] = p.Ores.GetValueOrDefault(key) + n;
            if (q.Reward.TryGetValue(MiningRules.Diamond, out var gems)) p.Mined[MiningRules.Diamond] = p.Mined.GetValueOrDefault(MiningRules.Diamond) + gems;
            p.QuestsDone++;
            Refill(p, q, now, rng);
        }

        private static IEnumerable<MiningQuestNeed> Open(MiningProfile p, string kind, Func<MiningQuest, bool> where) =>
            p.Quests.Where(q => q.Due != null && where(q)).SelectMany(q => q.Needs).Where(n => n.Kind == kind && n.Done < n.Count);

        public static void Dug(MiningProfile p, int depth, IReadOnlyDictionary<string, long> drops, long kills)
        {
            foreach (var n in Open(p, Ore, q => q.Depth == depth))
                n.Done = Math.Min(n.Count, n.Done + drops.GetValueOrDefault(n.Key));
            if (kills > 0)
                foreach (var n in Open(p, Kill, q => q.Depth == depth))
                    n.Done = Math.Min(n.Count, n.Done + kills);
        }

        public static void Smelted(MiningProfile p, string key, long count)
        {
            foreach (var n in Open(p, Alloy, _ => true).Where(n => n.Key == key))
                n.Done = Math.Min(n.Count, n.Done + count);
        }
    }
}
