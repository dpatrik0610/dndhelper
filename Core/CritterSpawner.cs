using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace dndhelper.Core
{
    public class CritterSpawner : BackgroundService
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);
        private const int MinWaitSeconds = 180;
        private const int MaxWaitSeconds = 360;
        private const int GoldenOdds = 50;

        private sealed record Spawn(string Id, bool Golden, long SpawnTimestamp);

        private readonly IHubContext<NotificationHub> _hub;
        private Spawn? _current;

        public CritterSpawner(IHubContext<NotificationHub> hub)
        {
            _hub = hub;
        }

        public int? TryClaim(string spawnId, bool golden)
        {
            var spawn = Volatile.Read(ref _current);
            if (spawn == null || spawn.Id != spawnId || spawn.Golden != golden)
                return null;

            var elapsed = Stopwatch.GetElapsedTime(spawn.SpawnTimestamp);
            if (elapsed >= Lifetime || Interlocked.CompareExchange(ref _current, null, spawn) != spawn)
                return null;

            return (int)elapsed.TotalMilliseconds;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(Random.Shared.Next(MinWaitSeconds, MaxWaitSeconds)), stoppingToken);
                var spawn = new Spawn(Guid.NewGuid().ToString("N"), Random.Shared.Next(GoldenOdds) == 0, Stopwatch.GetTimestamp());
                Volatile.Write(ref _current, spawn);
                await _hub.Clients.All.SendAsync("CritterSpawned", spawn.Id, spawn.Golden, stoppingToken);
            }
        }
    }
}
