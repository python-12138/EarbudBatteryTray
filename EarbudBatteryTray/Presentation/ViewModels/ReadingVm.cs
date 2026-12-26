// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EarbudBatteryTray.Presentation.ViewModels
{
    public sealed partial class ReadingVm : ObservableObject
    {
        public string Name { get; init; } = "";
        public string DeviceKey { get; init; } = "";
        public string? Label { get; init; }
        public int Pct { get; init; }
        public string? Source { get; init; }
        public bool Stale { get; init; }
        public bool Charging { get; init; }
        public DateTime UpdatedAt { get; init; }
        public int LowBatteryThreshold { get; init; }
        public string DeviceThresholdText { get; set; } = "";
        public bool UsesCustomThreshold { get; init; }

        [ObservableProperty]
        public partial bool ShowDetails { get; set; }

        public bool Low => Pct >= 0 && Pct <= LowBatteryThreshold && !Stale;
        public string ThresholdText => UsesCustomThreshold ? $"独立提醒：{LowBatteryThreshold}%" : $"通用提醒：{LowBatteryThreshold}%";
        public string ConnectionText => Stale ? "已断开 / 记忆值" : "已连接";
        public string ChargingText => Charging ? "充电中" : "未充电";
        public string UpdatedText => UpdatedAt == default ? "" : $"更新于 {UpdatedAt:HH:mm:ss}";
        // gray out remembered values: device sleeping, not necessarily idle-low
        public string Sub => string.Join(" · ", new[]
            { Label, ConnectionText, Charging ? ChargingText : null, Source, UpdatedText }
                .Where(s => !string.IsNullOrEmpty(s)));
    }
}
