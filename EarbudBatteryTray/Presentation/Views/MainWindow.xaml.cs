// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System.ComponentModel;
using System.Windows;
using EarbudBatteryTray.Presentation.ViewModels;

namespace EarbudBatteryTray.Presentation.Views
{
    public partial class MainWindow : Window
    {
        public MainViewModel ViewModel { get; }
        public bool ExitRequested { get; set; }

        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            ViewModel = vm;
            DataContext = vm;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!ExitRequested)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }
    }
}
