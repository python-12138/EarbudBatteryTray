// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System.Threading.Tasks;
using EarbudBatteryTray.Persistence;
using EarbudBatteryTray.Presentation.ViewModels;

namespace EarbudBatteryTray.Presentation
{
    // Facade the ViewModels use to reach app-level actions without coupling to
    // the concrete AppController (which also owns the tray icon).
    public interface IAppController
    {
        Config Config { get; }
        bool AutoStartOn { get; }
        void SetAutoStart(bool on);
        void OpenSettings();
        void HideMain();
        Task RefreshNowAsync();
        void SaveSettings(SettingsModel model);
        void RenameDevice(string deviceKey, string currentName);
        void SetDeviceLowBatteryThreshold(string deviceKey, int? threshold);
        void Exit();
    }
}
