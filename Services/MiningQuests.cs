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

        private const int BoardVersion = 6;
        private const double HardDiamondChance = 0.25;
        private const double HardCoreChance = 0.25;

        private sealed record Rank(string Key, int Ores, int KillLo, int KillHi, double Share, double Pay,
            int Bounty, int Prize, int Minutes, int Cooldown);

        private static readonly Rank Easy = new("easy", 1, 6, 9, 0.25, 1.10, 8, 2, 12, 30);
        private static readonly Rank Medium = new("medium", 2, 13, 18, 0.40, 1.15, 16, 3, 25, 30);
        private static readonly Rank Hard = new("hard", 3, 29, 36, 0.55, 1.20, 32, 5, 45, 120);
        private static readonly Rank[] Board = { Easy, Easy, Easy, Medium, Medium, Hard };

        private static readonly Dictionary<string, (string Title, string Line)[]> Pitches = new()
        {
            ["easy"] = new[]
            {
                ("Patch the Hull", "We scraped the barnacles off and found a hole in the hull. Bring me ore for a patch and kill anything getting in the way of the diggers."),
                ("Galley Stores", "The cook's worn a hole through his biggest pot. Bring me enough metal for another and clear out the vermin before the tide turns."),
                ("Rivets and Rigging", "The rigger's short of rings for the new lines. Bring up the ore for them and clear whatever's nesting around the seam."),
                ("Cannon Shot", "The gunner's ready to cast more shot. Haul up the metal and clear the way for the next crew down."),
                ("Ballast", "She's riding too high. I need heavy ore in that hold. Clear the beasts off the seam while you're down there."),
            },
            ["medium"] = new[]
            {
                ("New Anchor Chain", "Lost the anchor off Stormreach when the chain snapped. Bring me enough ore to make a new chain and clear the seam for the next crew."),
                ("A Cargo for Sharn", "A tower lord in Sharn offered me double for good ore. I'll pay you to fill the order and clear out the beasts on that level."),
                ("Bounty Below", "My last crew went down for ore and never came back. Kill what's been picking off the diggers and bring up their haul."),
                ("Armour the Prow", "The pirates off the Lhazaar coast like to ram. Bring me ore for a plate thick enough to take it, and clear out the seam."),
            },
            ["hard"] = new[]
            {
                ("The Captain's Commission", "The Admiralty wants a full load and won't wait past the deadline. The pay's good if you fill the order and clear the level."),
                ("Morg's Grand Venture", "I'm fitting out the ship for Xen'drik. I'll need a hold full of metal, and a level clear enough for my crew to haul it up."),
                ("A Hold Full of Glory", "Fill my hold and clear the level. Do that and I'll see your name makes it into the song about this trip."),
            },
        };

        private static int Level(MiningProfile p) => Math.Clamp(p.DeepestDepth, 1, MiningRules.MaxDepth);

        private static string BoardKey(MiningProfile p) => $"{BoardVersion}:{Level(p)}:{p.ForgeLevel}";

        private static int FloorFor(Rank rank, int level, Random rng) =>
            rank == Hard ? level
            : rank == Medium ? rng.Next(Math.Max(1, level - 1), level + 1)
            : rng.Next(Math.Max(1, level - 2), Math.Max(1, level - 1) + 1);

        private static List<T> Pick<T>(IEnumerable<T> from, int n, Random rng) => from.OrderBy(_ => rng.Next()).Take(n).ToList();

        private static MiningQuest Make(MiningProfile p, Rank rank, Random rng, DateTime? opens = null)
        {
            var level = Level(p);
            var depth = FloorFor(rank, level, rng);
            var cap = Math.Min(140, MiningRules.StatsFor(MiningRules.BestGear(p)).Capacity);
            var odds = MiningRules.Odds(depth, 0);
            var needs = new List<MiningQuestNeed>();
            var inputs = new HashSet<string>();
            long worth = 0;

            foreach (var (ore, chance) in Pick(odds, Math.Min(rank.Ores, odds.Count - 1), rng).OrderBy(o => o.Ore.Value))
            {
                var n = Math.Max(3, MiningRules.Nice(cap * chance * rank.Share));
                needs.Add(new MiningQuestNeed { Kind = Ore, Key = ore.Key, Count = n });
                inputs.Add(ore.Key);
                worth += n * MiningRules.SellPrice(p, ore.Key);
            }

            var maxTier = MiningRules.Forges[Math.Clamp(p.ForgeLevel, 1, MiningRules.MaxForge) - 1].MaxTier;
            if (rank == Hard && depth >= MiningRules.AlloyFrom && depth <= maxTier)
            {
                var alloy = MiningRules.AlloyFor(depth);
                var n = rng.Next(2, 4);
                needs.Add(new MiningQuestNeed { Kind = Alloy, Key = alloy.Key, Count = n });
                inputs.UnionWith(alloy.Recipe.Keys);
                worth += n * alloy.Recipe.Sum(r => r.Value * MiningRules.SellPrice(p, r.Key));
            }

            var kills = rng.Next(rank.KillLo, rank.KillHi + 1) + depth / 4;
            needs.Add(new MiningQuestNeed { Kind = Kill, Key = "monster", Count = kills });
            var reward = new Dictionary<string, long>();
            var prize = odds.LastOrDefault(o => !inputs.Contains(o.Ore.Key)).Ore;
            if (prize != null) reward[prize.Key] = rank.Prize;
            if (rank == Hard && depth >= MiningRules.DiamondFrom)
            {
                var roll = rng.NextDouble();
                if (roll < HardDiamondChance) reward[MiningRules.Diamond] = 1;
                else if (depth >= MiningRules.SalamanderDepth && depth <= MiningRules.SalamanderDepth + 1
                    && roll < HardDiamondChance + HardCoreChance)
                    reward[MiningRules.MagmaCore] = 1;
            }

            var (title, line) = Pitches[rank.Key][rng.Next(Pitches[rank.Key].Length)];
            return new MiningQuest
            {
                Id = Guid.NewGuid().ToString("N")[..10],
                Rank = rank.Key,
                Title = title,
                Line = line,
                Depth = depth,
                Needs = needs,
                Coins = (long)Math.Ceiling(worth * rank.Pay) + (rank.Bounty + kills) * odds[0].Ore.Value,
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
                if (q.Due is { } expired) Refill(p, q, expired, rng);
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
            MiningRules.AddFeat(p, $"job-{q.Rank}");
            Refill(p, q, now, rng);
        }

        private static IEnumerable<MiningQuestNeed> Open(MiningProfile p, string kind, Func<MiningQuest, bool> where) =>
            p.Quests.Where(q => q.Due != null && where(q)).SelectMany(q => q.Needs).Where(n => n.Kind == kind && n.Done < n.Count);

        public static void Dug(MiningProfile p, int depth, IReadOnlyDictionary<string, long> minedOre, long kills)
        {
            foreach (var n in Open(p, Ore, q => q.Depth == depth))
                n.Done = Math.Min(n.Count, n.Done + minedOre.GetValueOrDefault(n.Key));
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
