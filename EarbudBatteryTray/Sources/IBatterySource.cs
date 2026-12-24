// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Models;

namespace EarbudBatteryTray.Sources
{
    public interface IBatterySource
    {
        string DisplayName { get; }
        Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default);
    }
}
