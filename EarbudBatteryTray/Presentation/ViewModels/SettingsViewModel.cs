// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EarbudBatteryTray.Presentation;

namespace EarbudBatteryTray.Presentation.ViewModels
{
    public sealed partial class SettingsViewModel : ObservableObject
    {
        private readonly IAppController _controller;

        public SettingsViewModel(IAppController controller)
        {
            _controller = controller;
            Keyword = controller.Config.Keyword;
            PollSeconds = controller.Config.PollSeconds.ToString();
            ShowNumber = controller.Config.ShowNumber;
            LowBatteryThreshold = controller.Config.LowBatteryThreshold.ToString();
            LowBatteryNotification = controller.Config.LowBatteryNotification;
            AutoStart = controller.AutoStartOn;
            SaveCommand = new RelayCommand(Save);
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
        }

        [ObservableProperty]
        public partial string Keyword { get; set; }

        [ObservableProperty]
        public partial string PollSeconds { get; set; }

        [ObservableProperty]
        public partial bool ShowNumber { get; set; }

        [ObservableProperty]
        public partial string LowBatteryThreshold { get; set; }

        [ObservableProperty]
        public partial bool LowBatteryNotification { get; set; }

        [ObservableProperty]
        public partial bool AutoStart { get; set; }

        public event Action? CloseRequested;

        public IRelayCommand SaveCommand { get; }
        public IRelayCommand CloseCommand { get; }

        private void Save()
        {
            if (!int.TryParse(PollSeconds.Trim(), out int poll) || poll < 10) poll = 60;
            PollSeconds = poll.ToString();
            if (!int.TryParse(LowBatteryThreshold.Trim(), out int threshold) || threshold < 0 || threshold > 100)
                threshold = 50;
            LowBatteryThreshold = threshold.ToString();
            _controller.SaveSettings(new SettingsModel(Keyword.Trim(), poll, ShowNumber, threshold, LowBatteryNotification));
            _controller.SetAutoStart(AutoStart);
            CloseRequested?.Invoke();
        }
    }
}
