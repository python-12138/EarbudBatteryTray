// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using EarbudBatteryTray.Diagnostics;
using EarbudBatteryTray.Infrastructure;
using EarbudBatteryTray.Models;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Presentation.ViewModels;
using EarbudBatteryTray.Presentation.Views;
using EarbudBatteryTray.Services;
using WF = System.Windows.Forms;

namespace EarbudBatteryTray.Presentation
{
    // Presentation host: owns the tray icon, context menu, polling timer, window
    // lifecycle, auto-start toggle and low-battery notification. All battery
    // collection/dedup/caching is delegated to BatteryMonitor.
    public sealed class AppController : IAppController, IDisposable
    {
        private readonly WF.NotifyIcon _icon;
        private readonly WF.ContextMenuStrip _menu;
        private readonly WF.ToolStripMenuItem _autoItem;
        private readonly DispatcherTimer _timer;
        private readonly Config _cfg;
        private readonly BatteryMonitor _monitor;
        private readonly IRenameStore _renames;
        private MainWindow? _window;
        private SettingsWindow? _settings;
        private Icon? _ownedIcon;
        private bool _busy;
        private bool _first = true;
        private string _lastText = "";
        private int _lastPct = -1;
        private bool _lastCharging;
        private bool _wasLow;

        public AppController(Config cfg, BatteryMonitor monitor, IRenameStore renames)
        {
            _cfg = cfg;
            _monitor = monitor;
            _renames = renames;

            _autoItem = new WF.ToolStripMenuItem("开机自动启动") { Checked = AutoStartOn };
            _autoItem.Click += (_, _) => SetAutoStart(!_autoItem.Checked);

            _menu = new WF.ContextMenuStrip();
            _menu.Items.Add("打开主界面", null, (_, _) => ShowMain());
            _menu.Items.Add("设置…", null, (_, _) => OpenSettings());
            _menu.Items.Add("立即刷新", null, (_, _) => _ = RefreshNowAsync());
            _menu.Items.Add(new WF.ToolStripSeparator());
            _menu.Items.Add(_autoItem);
            _menu.Items.Add("探测报告(probe.txt)", null, async (_, _) => { await Probe.RunAsync(); OpenProbe(); });
            _menu.Items.Add(new WF.ToolStripSeparator());
            _menu.Items.Add("退出", null, (_, _) => Exit());

            _icon = new WF.NotifyIcon
            {
                Visible = true,
                Text = "外设电量：初始化…",
                Icon = IconPaint.Build(-1, false),
                ContextMenuStrip = _menu,
            };
            _ownedIcon = _icon.Icon;
            _icon.MouseClick += (_, e) => { if (e.Button == WF.MouseButtons.Left) ShowMain(); };

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(10, _cfg.PollSeconds)) };
            _timer.Tick += (_, _) => _ = RefreshNowAsync();
            _timer.Start();

            _ = RefreshNowAsync();
        }

        public void SetDeviceLowBatteryThreshold(string deviceKey, int? threshold)
        {
            if (threshold is >= 0 and <= 100)
                _cfg.DeviceLowBatteryThresholds[deviceKey] = threshold.Value;
            else
                _cfg.DeviceLowBatteryThresholds.Remove(deviceKey);
            _cfg.Save();
            _ = RefreshNowAsync();
        }

        public Config Config => _cfg;
        public bool AutoStartOn => AutoStartRegistry.IsEnabled();

        public void SetAutoStart(bool on)
        {
            AutoStartRegistry.Set(on);
            _autoItem.Checked = on;
        }

        public void SaveSettings(SettingsModel model)
        {
            _cfg.Keyword = model.Keyword;
            _cfg.PollSeconds = model.PollSeconds;
            _cfg.ShowNumber = model.ShowNumber;
            _cfg.LowBatteryThreshold = Math.Clamp(model.LowBatteryThreshold, 0, 100);
            _cfg.LowBatteryNotification = model.LowBatteryNotification;
            _cfg.Save();
            _timer.Interval = TimeSpan.FromSeconds(Math.Max(10, model.PollSeconds));
            _first = true; // force icon repaint even if readings are unchanged
            _ = RefreshNowAsync();
        }

        public void RenameDevice(string deviceKey, string currentName)
        {
            var dlg = new RenameWindow(deviceKey, currentName) { Owner = _window };
            if (dlg.ShowDialog() == true)
            {
                if (string.IsNullOrWhiteSpace(dlg.NewName))
                    _renames.RemoveCustomName(deviceKey);
                else
                    _renames.SetCustomName(deviceKey, dlg.NewName);
                _ = RefreshNowAsync();
            }
        }

        public async Task RefreshNowAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                var snap = await _monitor.PollAsync(_cfg.Keyword, _cfg.LowBatteryThreshold);
                ApplySnapshot(snap);
            }
            catch (Exception ex)
            {
                AppLog.Write("poll EX: " + ex);
            }
            finally { _busy = false; }
        }

        private void ApplySnapshot(BatterySnapshot snap)
        {
            var sb = new StringBuilder();
            foreach (var r in snap.Readings)
            {
                if (sb.Length > 0) sb.Append('\n');
                string disp = _renames.GetCustomName(r.Name) ?? r.Name;
                sb.Append(r.Label is null ? $"{disp}  {r.Percent}%" : $"{disp} {r.Label}  {r.Percent}%");
                if (r.Stale) sb.Append("（记忆）");
            }
            if (snap.Readings.Count == 0)
                sb.Append(_cfg.Keyword.Length > 0 ? $"未检测到「{_cfg.Keyword}」电量" : "未检测到外设电量（设备需在系统上报电池）");

            string text = sb.ToString();
            if (_first || text != _lastText || snap.MainPercent != _lastPct || snap.MainCharging != _lastCharging)
            {
                _first = false;
                _lastText = text;
                _lastPct = snap.MainPercent;
                _lastCharging = snap.MainCharging;
                _icon.Text = Truncate(text.Replace('\n', ' '), 127);
                var newIcon = IconPaint.Build(snap.MainPercent, _cfg.ShowNumber, snap.MainCharging);
                _icon.Icon = newIcon;
                _ownedIcon?.Dispose();
                _ownedIcon = newIcon;
            }

            _window?.ViewModel.ApplySnapshot(snap);

            if (snap.FailedSources.Count > 0)
                AppLog.Write("battery sources unavailable: " + string.Join(", ", snap.FailedSources));

            bool anyDeviceLow = false;
            foreach (var reading in snap.Readings)
            {
                int threshold = _cfg.DeviceLowBatteryThresholds.TryGetValue(reading.Name, out var custom)
                    ? custom : _cfg.LowBatteryThreshold;
                if (!reading.Stale && reading.Percent >= 0 && reading.Percent <= threshold)
                {
                    anyDeviceLow = true;
                    break;
                }
            }

            if (anyDeviceLow && !_wasLow && _cfg.LowBatteryNotification)
            {
                try
                {
                    _icon.ShowBalloonTip(5000, "外设电量偏低", Truncate(text.Replace('\n', '；'), 200), WF.ToolTipIcon.Warning);
                }
                catch { }
            }
            _wasLow = anyDeviceLow;
        }

        public void ShowMain()
        {
            AppLog.Write("ShowWindow enter");
            if (_window == null) _window = new MainWindow(new MainViewModel(this, _renames));
            AppLog.Write("window created, IsVisible=" + _window.IsVisible);
            if (!_window.IsVisible) _window.Show();
            _window.Activate();
            AppLog.Write("ShowWindow done");
        }

        public void OpenSettings()
        {
            if (_settings == null)
            {
                var vm = new SettingsViewModel(this);
                vm.CloseRequested += CloseSettings;
                _settings = new SettingsWindow(vm);
                var w = _settings;
                w.Closed += (_, _) => { if (ReferenceEquals(_settings, w)) _settings = null; };
            }
            if (!_settings.IsVisible) _settings.Show();
            _settings.Activate();
        }

        private void CloseSettings() => _settings?.Close();

        public void HideMain() => _window?.Hide();

        public void Exit()
        {
            if (_window != null) _window.ExitRequested = true;
            _icon.Visible = false;
            Application.Current.Shutdown();
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..(max - 3)] + "...";

        private static void OpenProbe()
        {
            try
            {
                string dir = Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory)!;
                Process.Start(new ProcessStartInfo(Path.Combine(dir, "probe.txt")) { UseShellExecute = true });
            }
            catch { }
        }

        public void Dispose()
        {
            _timer.Stop();
            _icon.Visible = false;
            _ownedIcon?.Dispose();
            _icon.Dispose();
            _menu.Dispose();
        }
    }
}
