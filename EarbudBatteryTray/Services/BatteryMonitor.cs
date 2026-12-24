// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Models;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Sources;

namespace EarbudBatteryTray.Services
{
    // Orchestrates every battery source, dedups by name (registration order wins),
    // merges the remembered last-good values, and reduces the raw list into a
    // presentable snapshot (main reading, source summary, low-battery flag).
    public sealed class BatteryMonitor
    {
        private readonly IReadOnlyList<IBatterySource> _sources;
        private readonly IReadingCache _cache;
        private readonly IReadingHistory? _history;

        public BatteryMonitor(IReadOnlyList<IBatterySource> sources, IReadingCache cache, IReadingHistory? history = null)
        {
            _sources = sources;
            _cache = cache;
            _history = history;
        }

        public async Task<BatterySnapshot> PollAsync(string keyword, int lowBatteryThreshold = 20, CancellationToken ct = default)
        {
            var results = await Task.WhenAll(_sources.Select(s => ReadSourceAsync(s, keyword, ct))).ConfigureAwait(false);

            var readings = new List<Reading>();
            var summary = new List<string>();
            var failures = new List<string>();
            for (int i = 0; i < _sources.Count; i++)
            {
                var result = results[i];
                if (result.Error is not null)
                {
                    failures.Add(_sources[i].DisplayName);
                    continue;
                }

                var list = result.Readings!;
                if (list.Count > 0) summary.Add(_sources[i].DisplayName);
                foreach (var r in list)
                {
                    bool dup = readings.Any(x => string.Equals(x.Name, r.Name, StringComparison.OrdinalIgnoreCase));
                    if (!dup) readings.Add(r);
                }
            }

            _cache.MergeStale(readings);
            _cache.SaveFresh(readings);
            _history?.Append(readings, DateTime.Now);

            int mainPct = -1;
            bool mainCharging = false;
            bool anyLow = false;
            foreach (var r in readings)
            {
                if (!r.Stale && mainPct < 0) { mainPct = r.Percent; mainCharging = r.Charging; }
                if (!r.Stale && r.Percent >= 0 && r.Percent <= lowBatteryThreshold) anyLow = true;
            }

            string src = summary.Count > 0 ? string.Join(" + ", summary) : "无数据";
            return new BatterySnapshot(readings, src, mainPct, mainCharging, anyLow, DateTime.Now, failures);
        }

        private static async Task<SourceResult> ReadSourceAsync(IBatterySource source, string keyword, CancellationToken ct)
        {
            try
            {
                return new SourceResult(await source.ReadAsync(keyword, ct).ConfigureAwait(false), null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new SourceResult(null, ex);
            }
        }

        private sealed record SourceResult(IReadOnlyList<Reading>? Readings, Exception? Error);
    }
}
