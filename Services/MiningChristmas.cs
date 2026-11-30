using dndhelper.Models;
using System;
using System.Collections.Generic;

namespace dndhelper.Services
{
    public sealed record MiningChristmasCalendar(long StartsAt, long ServerNow, IReadOnlyList<int> Gifts, IReadOnlyList<int> Claimed);

    public static class MiningChristmas
    {
        private static readonly int[] Gifts =
        {
            5, 6, 5, 8, 10, 5, 15, 5, 6, 10, 5, 8, 5,
            15, 10, 6, 5, 8, 5, 10, 20, 6, 8, 25, 50,
        };

        private static DateTimeOffset Start(DateTimeOffset utc)
        {
            var year = utc.Month == 12 && utc.Day > Gifts.Length ? utc.Year + 1 : utc.Year;
            return new DateTimeOffset(year, 12, 1, 0, 0, 0, TimeSpan.Zero);
        }

        public static MiningChristmasCalendar Calendar(MiningProfile profile, DateTimeOffset now)
        {
            var start = Start(now.ToUniversalTime());
            return new(start.ToUnixTimeMilliseconds(), now.ToUnixTimeMilliseconds(), Gifts,
                profile.ChristmasClaimYear == start.Year ? profile.ChristmasClaimedDays : Array.Empty<int>());
        }

        public static void Claim(MiningProfile profile, int day, DateTimeOffset now)
        {
            MiningRules.AtCamp(profile);
            var start = Start(now.ToUniversalTime());
            if (now < start || now >= start.AddDays(Gifts.Length))
                throw new InvalidOperationException("The Christmas calendar opens December 1–25 UTC.");
            if (day < 1 || day > Gifts.Length || now < start.AddDays(day - 1))
                throw new InvalidOperationException("That Christmas door hasn't opened yet.");
            if (profile.ChristmasClaimYear != start.Year)
            {
                profile.ChristmasClaimYear = start.Year;
                profile.ChristmasClaimedDays.Clear();
            }
            if (profile.ChristmasClaimedDays.Contains(day)) return;
            profile.Coins += Gifts[day - 1];
            profile.ChristmasClaimedDays.Add(day);
        }
    }
}
