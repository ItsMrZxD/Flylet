using Flylet.Core.Helpers;
using Flylet.Helpers;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace Flylet.Navigation
{
    /// <summary>
    /// Settings > General: startup, language, which flyout to use, tray icon, reset and about.
    /// </summary>
    public partial class GeneralTab : UserControl
    {
        public GeneralTab()
        {
            InitializeComponent();
            Loaded += GeneralTab_Loaded;
        }

        // Only asks the Store when someone opens this page, and only once
        private async void GeneralTab_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= GeneralTab_Loaded;

            // Only shown once Flylet has logged a crash, so a normal install never sees it
            if (CrashLog.HasLogs())
            {
                CrashLogsLink.Visibility = Visibility.Visible;
            }

            if (await StoreUpdateChecker.IsUpdateAvailableAsync())
            {
                UpdatePanel.Visibility = Visibility.Visible;
            }
        }

        private void OpenInStoreButton_Click(object sender, RoutedEventArgs e)
        {
            StoreUpdateChecker.OpenStorePage();
        }

        private void CrashLogsLink_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo()
                {
                    FileName = CrashLog.Folder,
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private void RateAndReviewButton_Click(object sender, RoutedEventArgs e)
        {
            // The app has no global error handler, so a PC without the Store app must not crash it here
            try
            {
                Process.Start(new ProcessStartInfo()
                {
                    FileName = "ms-windows-store://review/?ProductId=9npss6nw7t23",
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }
    }
}
