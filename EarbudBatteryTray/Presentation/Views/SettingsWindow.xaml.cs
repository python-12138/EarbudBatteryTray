// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System.Windows;
using EarbudBatteryTray.Presentation.ViewModels;

namespace EarbudBatteryTray.Presentation.Views
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow(SettingsViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            vm.CloseRequested += Close;
        }
    }
}
