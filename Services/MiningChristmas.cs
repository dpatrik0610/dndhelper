using dndhelper.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace dndhelper.Services
{
    public sealed record MiningChristmasCalendar(long StartsAt, long ServerNow, IReadOnlyList<int> Gifts, IReadOnlyList<int> Claimed,
        IReadOnlyDictionary<int, IReadOnlyDictionary<string, long>> BonusGifts, int? BlessingDay);

    public static class MiningChristmas
    {
        public const string Blessing = "christmas";
        private const int OreGift = 1000;
        private const int BlessingHours = 6;

        private static readonly int[] LegacyCoins =
        {
            5, 6, 5, 8, 10, 5, 15, 5, 6, 10, 5, 8, 5,
            15, 10, 6, 5, 8, 5, 10, 20, 6, 8, 25, 50,
        };
        private static readonly int[] Gifts = LegacyCoins.Select(coins => coins * 200).ToArray();

        private static readonly IReadOnlyDictionary<int, IReadOnlyDictionary<string, long>> BonusGifts =
            new Dictionary<int, IReadOnlyDictionary<string, long>>
            {
                [5] = new Dictionary<string, long> { ["copper"] = OreGift },
                [10] = new Dictionary<string, long> { ["iron"] = OreGift },
                [15] = new Dictionary<string, long> { ["gold"] = OreGift },
                [20] = new Dictionary<string, long> { ["coldIron"] = OreGift },
                [24] = new Dictionary<string, long> { [MiningRules.Diamond] = 1 },
                [25] = new Dictionary<string, long> { ["platinum"] = OreGift, [MiningRules.Diamond] = 1 },
            };

        private static DateTimeOffset Start(DateTimeOffset utc)
        {
            var year = utc.Month == 12 && utc.Day > Gifts.Length ? utc.Year + 1 : utc.Year;
            return new DateTimeOffset(year, 12, 1, 0, 0, 0, TimeSpan.Zero);
        }

        public static MiningChristmasCalendar Calendar(MiningProfile profile, DateTimeOffset now)
        {
            var start = Start(now.ToUniversalTime());
            IReadOnlyList<int> claimed = profile.ChristmasClaimYear == start.Year ? profile.ChristmasClaimedDays : Array.Empty<int>();
            var blessingDay = profile.ChristmasBlessingDay;
            return new(start.ToUnixTimeMilliseconds(), now.ToUnixTimeMilliseconds(), Gifts, claimed, BonusGifts,
                claimed.Contains(blessingDay) ? blessingDay : null);
        }

        public static bool UpgradeClaimedCoins(MiningProfile profile)
        {
            if (profile.ChristmasCoinsRebalanced || profile.ChristmasClaimedDays.Count == 0) return false;
            profile.Coins += profile.ChristmasClaimedDays.Sum(day => Gifts[day - 1] - LegacyCoins[day - 1]);
            profile.ChristmasCoinsRebalanced = true;
            return true;
        }

        public static void Claim(MiningProfile profile, int day, DateTimeOffset now, Random rng)
        {
            MiningRules.AtCamp(profile);
            var start = Start(now.ToUniversalTime());
            if (now < start || now >= start.AddDays(Gifts.Length))
                throw new InvalidOperationException("The Christmas calendar opens December 1–25 UTC.");
            if (day < 1 || day > Gifts.Length || now < start.AddDays(day - 1))
                throw new InvalidOperationException("That Christmas door hasn't opened yet.");
            UpgradeClaimedCoins(profile);
            if (profile.ChristmasClaimYear != start.Year)
            {
                profile.ChristmasClaimYear = start.Year;
                profile.ChristmasClaimedDays.Clear();
                profile.ChristmasBlessingDay = 0;
            }
            if (profile.ChristmasClaimedDays.Contains(day)) return;
            if (profile.ChristmasBlessingDay == 0)
            {
                var unopened = Enumerable.Range(1, Gifts.Length).Except(profile.ChristmasClaimedDays).ToArray();
                profile.ChristmasBlessingDay = unopened[rng.Next(unopened.Length)];
            }
            profile.Coins += Gifts[day - 1];
            profile.ChristmasCoinsRebalanced = true;
            if (BonusGifts.TryGetValue(day, out var bonus))
                foreach (var (key, amount) in bonus)
                {
                    profile.Ores[key] = profile.Ores.GetValueOrDefault(key) + amount;
                    if (key == MiningRules.Diamond) profile.Mined[key] = profile.Mined.GetValueOrDefault(key) + amount;
                }
            if (day == profile.ChristmasBlessingDay)
                profile.Blessings[Blessing] = now.UtcDateTime.AddHours(BlessingHours);
            profile.ChristmasClaimedDays.Add(day);
        }
    }
}
