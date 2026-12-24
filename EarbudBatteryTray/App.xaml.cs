// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.Windows;
using EarbudBatteryTray.Diagnostics;
using EarbudBatteryTray.Infrastructure;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Presentation;
using EarbudBatteryTray.Services;
using EarbudBatteryTray.Sources;

namespace EarbudBatteryTray
{
    public partial class App : Application
    {
        private AppController? _controller;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            AppLog.Write("OnStartup args=[" + string.Join(",", e.Args) + "]");
            DispatcherUnhandledException += (s, a) => AppLog.Write("Dispatcher EX: " + a.Exception);

            if (e.Args.Length > 0 && e.Args[0] == "--probe")
            {
                await Probe.RunAsync(Array.Exists(e.Args, arg => string.Equals(arg, "--json", StringComparison.OrdinalIgnoreCase)));
                Shutdown();
                return;
            }

            try
            {
                var config = Config.Load();
                var cache = new ReadingCache();
                var renames = new RenameStore();
                var history = new SqliteReadingHistory();
                var sources = new IBatterySource[]
                {
                    new BleSource(),
                    new BatteryClassSource(),
                    new HidPlusPlusSource(),
                    new VendorHidSource(),
                    new BtBatterySource(),
                    new XInputSource(),
                };
                var monitor = new BatteryMonitor(sources, cache, history);
                _controller = new AppController(config, monitor, renames);
                AppLog.Write("AppController created");
            }
            catch (Exception ex)
            {
                AppLog.Write("AppController EX: " + ex);
                throw;
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _controller?.Dispose();
            base.OnExit(e);
        }
    }
}
