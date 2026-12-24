using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EarbudBatteryTray.Models;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Services;
using EarbudBatteryTray.Sources;
using Xunit;

namespace EarbudBatteryTray.Tests;

public sealed class BatteryMonitorTests
{
    [Fact]
    public async Task PollAsync_DeduplicatesByNameUsingSourceOrder()
    {
        var first = new FakeSource("BLE", new Reading("Headset", "L", 80, "BLE"));
        var second = new FakeSource("HID", new Reading("headset", "R", 60, "HID"));
        var monitor = new BatteryMonitor(new[] { first, second }, new FakeCache());

        BatterySnapshot snapshot = await monitor.PollAsync("");

        var reading = Assert.Single(snapshot.Readings);
        Assert.Equal("Headset", reading.Name);
        Assert.Equal(80, reading.Percent);
        Assert.Equal("BLE + HID", snapshot.SourceSummary);
    }

    [Fact]
    public async Task PollAsync_SetsLowBatteryWhenFreshReadingIsAtThreshold()
    {
        var source = new FakeSource("BLE", new Reading("Headset", null, 20, "BLE"));
        var monitor = new BatteryMonitor(new[] { source }, new FakeCache());

        BatterySnapshot snapshot = await monitor.PollAsync("");

        Assert.True(snapshot.AnyLow);
        Assert.Equal(20, snapshot.MainPercent);
        Assert.False(snapshot.MainCharging);
    }

    [Fact]
    public async Task PollAsync_UsesConfiguredLowBatteryThreshold()
    {
        var source = new FakeSource("BLE", new Reading("Headset", null, 25, "BLE"));
        var monitor = new BatteryMonitor(new[] { source }, new FakeCache());

        BatterySnapshot snapshot = await monitor.PollAsync("", 25);

        Assert.True(snapshot.AnyLow);
    }

    [Fact]
    public async Task PollAsync_MergesStaleReadingsBeforeBuildingSnapshot()
    {
        var cache = new FakeCache
        {
            StaleReadings = new List<Reading>
            {
                new("Offline headset", "上次 01-01 10:00", 55, "记忆", true)
            }
        };
        var monitor = new BatteryMonitor(
            new[] { new FakeSource("BLE") },
            cache);

        BatterySnapshot snapshot = await monitor.PollAsync("");

        var reading = Assert.Single(snapshot.Readings);
        Assert.Equal("Offline headset", reading.Name);
        Assert.True(reading.Stale);
        Assert.Equal(-1, snapshot.MainPercent);
        Assert.False(snapshot.AnyLow);
    }

    [Fact]
    public async Task PollAsync_ContinuesWhenOneSourceFails()
    {
        var working = new FakeSource("BLE", new Reading("Headset", null, 74, "BLE"));
        var failing = new ThrowingSource("HID");
        var monitor = new BatteryMonitor(new IBatterySource[] { failing, working }, new FakeCache());

        BatterySnapshot snapshot = await monitor.PollAsync("");

        var reading = Assert.Single(snapshot.Readings);
        Assert.Equal("Headset", reading.Name);
        Assert.Equal(new[] { "HID" }, snapshot.FailedSources);
    }

    private sealed class FakeSource : IBatterySource
    {
        private readonly IReadOnlyList<Reading> _readings;

        public FakeSource(string displayName, params Reading[] readings)
        {
            DisplayName = displayName;
            _readings = readings;
        }

        public string DisplayName { get; }

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => Task.FromResult(_readings);
    }

    private sealed class FakeCache : IReadingCache
    {
        public List<Reading> StaleReadings { get; init; } = new();

        public void MergeStale(List<Reading> readings) => readings.AddRange(StaleReadings);

        public void SaveFresh(IReadOnlyList<Reading> readings)
        {
        }
    }

    private sealed class ThrowingSource : IBatterySource
    {
        public ThrowingSource(string displayName) => DisplayName = displayName;

        public string DisplayName { get; }

        public Task<IReadOnlyList<Reading>> ReadAsync(string keyword, CancellationToken ct = default)
            => throw new InvalidOperationException("simulated source failure");
    }
}
