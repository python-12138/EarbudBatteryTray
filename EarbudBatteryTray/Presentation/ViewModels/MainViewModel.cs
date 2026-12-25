// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarbudBatteryTray.Models;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Presentation;

namespace EarbudBatteryTray.Presentation.ViewModels
{
    public sealed partial class MainViewModel : ObservableObject
    {
        private readonly IAppController _controller;
        private readonly IRenameStore _renames;

        public MainViewModel(IAppController controller, IRenameStore renames)
        {
            _controller = controller;
            _renames = renames;
            SettingsCommand = new RelayCommand(controller.OpenSettings);
            RefreshCommand = new AsyncRelayCommand(controller.RefreshNowAsync);
            MinimizeCommand = new RelayCommand(controller.HideMain);
            RenameCommand = new RelayCommand<ReadingVm>(Rename);
            SaveDeviceThresholdCommand = new RelayCommand<ReadingVm>(SaveDeviceThreshold);
        }

        public ObservableCollection<ReadingVm> Readings { get; } = new();

        [ObservableProperty]
        public partial string StatusText { get; set; } = "启动中…";

        [ObservableProperty]
        public partial ImageSource? WindowIcon { get; set; }

        [ObservableProperty]
        public partial Visibility EmptyHintVisibility { get; set; } = Visibility.Collapsed;

        [ObservableProperty]
        public partial bool ShowDetails { get; set; }

        public IRelayCommand SettingsCommand { get; }
        public IRelayCommand RefreshCommand { get; }
        public IRelayCommand MinimizeCommand { get; }
        public IRelayCommand<ReadingVm> RenameCommand { get; }
        public IRelayCommand<ReadingVm> SaveDeviceThresholdCommand { get; }

        private void Rename(ReadingVm? vm)
        {
            if (vm is null) return;
            _controller.RenameDevice(vm.DeviceKey, vm.Name);
        }

        private void SaveDeviceThreshold(ReadingVm? vm)
        {
            if (vm is null) return;
            if (string.IsNullOrWhiteSpace(vm.DeviceThresholdText))
            {
                _controller.SetDeviceLowBatteryThreshold(vm.DeviceKey, null);
                return;
            }
            if (int.TryParse(vm.DeviceThresholdText.Trim(), out var threshold) && threshold is >= 0 and <= 100)
                _controller.SetDeviceLowBatteryThreshold(vm.DeviceKey, threshold);
        }

        public void ApplySnapshot(BatterySnapshot snap)
        {
            Readings.Clear();
            foreach (var r in snap.Readings)
            {
                var hasCustomThreshold = _controller.Config.DeviceLowBatteryThresholds.TryGetValue(r.Name, out var deviceThreshold);
                Readings.Add(new ReadingVm
                {
                    Name = _renames.GetCustomName(r.Name) ?? r.Name,
                    DeviceKey = r.Name,
                    Label = r.Label, Pct = r.Percent,
                    Source = r.Source, Stale = r.Stale, Charging = r.Charging,
                    UpdatedAt = snap.When,
                    LowBatteryThreshold = hasCustomThreshold ? deviceThreshold : _controller.Config.LowBatteryThreshold,
                    DeviceThresholdText = hasCustomThreshold ? deviceThreshold.ToString() : "",
                    UsesCustomThreshold = hasCustomThreshold,
                });
            }
            EmptyHintVisibility = Readings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            StatusText = snap.FailedSources.Count == 0
                ? $"{snap.SourceSummary} · {snap.When:HH:mm:ss}"
                : $"{snap.SourceSummary} · {snap.FailedSources.Count} 个来源异常 · {snap.When:HH:mm:ss}";
            WindowIcon = IconPaint.BuildWpf(snap.MainPercent, _controller.Config.ShowNumber, snap.MainCharging);
        }
    }
}
