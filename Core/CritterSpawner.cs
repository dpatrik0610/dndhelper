using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using System;
using System.Collections.Concurrent;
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
        private readonly ConcurrentDictionary<string, long> _decoys = new();
        private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _decoyClaims = new();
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

        public bool TryReportDecoyClaim(string spawnId, string userId)
        {
            if (!_decoys.TryGetValue(spawnId, out var createdAt))
                return false;

            if (Stopwatch.GetElapsedTime(createdAt) >= Lifetime)
            {
                _decoys.TryRemove(spawnId, out _);
                _decoyClaims.TryRemove(spawnId, out _);
                return false;
            }

            return _decoyClaims.TryGetValue(spawnId, out var claimers)
                && claimers.TryAdd(userId, 0);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var waitSeconds = Random.Shared.Next(MinWaitSeconds, MaxWaitSeconds);
                var decoyWaitSeconds = Random.Shared.Next(30, waitSeconds - 30);
                await Task.Delay(TimeSpan.FromSeconds(decoyWaitSeconds), stoppingToken);

                foreach (var decoy in _decoys)
                {
                    if (Stopwatch.GetElapsedTime(decoy.Value) < Lifetime) continue;
                    _decoys.TryRemove(decoy.Key, out _);
                    _decoyClaims.TryRemove(decoy.Key, out _);
                }

                var decoyId = Guid.NewGuid().ToString("N");
                var golden = Random.Shared.Next(GoldenOdds) == 0;
                _decoys[decoyId] = Stopwatch.GetTimestamp();
                _decoyClaims[decoyId] = new ConcurrentDictionary<string, byte>();
                await _hub.Clients.Group(NotificationHub.CritterDecoySupportGroup)
                    .SendAsync("CritterSpawned", decoyId, golden, true, stoppingToken);

                await Task.Delay(TimeSpan.FromSeconds(waitSeconds - decoyWaitSeconds), stoppingToken);
                var spawn = new Spawn(Guid.NewGuid().ToString("N"), Random.Shared.Next(GoldenOdds) == 0, Stopwatch.GetTimestamp());
                Volatile.Write(ref _current, spawn);
                await _hub.Clients.All.SendAsync("CritterSpawned", spawn.Id, spawn.Golden, stoppingToken);
            }
        }
    }
}
