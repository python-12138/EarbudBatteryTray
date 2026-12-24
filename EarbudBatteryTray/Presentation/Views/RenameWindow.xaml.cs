// @AI-GEN
// Generator: CC
// Date: 2026-12-23
using System.Windows;

namespace EarbudBatteryTray.Presentation.Views
{
    public partial class RenameWindow : Window
    {
        public string NewName { get; private set; } = "";

        public RenameWindow(string originalName, string currentName)
        {
            InitializeComponent();
            if (!string.Equals(originalName, currentName, System.StringComparison.Ordinal))
                OriginalNameText.Text = "原名：" + originalName;
            else
                OriginalNameText.Visibility = Visibility.Collapsed;
            NameBox.Text = currentName;
            Loaded += (_, _) => { NameBox.SelectAll(); NameBox.Focus(); };
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            NewName = NameBox.Text.Trim();
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
