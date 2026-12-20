using System;
using System.Diagnostics;
using System.Management;
using System.Security.Principal;

namespace Flylet.UI
{
    internal class SystemTheme
    {
        private const string PersonalizeKey = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize";
        private const string SysThemeValueName = "SystemUsesLightTheme";

        public static event EventHandler<SystemThemeChangedEventArgs> SystemThemeChanged;

        public static bool GetIsSystemLightTheme() => ReadDWord(SysThemeValueName);

        private static bool ReadDWord(string valueName)
        {
            using var regkey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(PersonalizeKey);

            // A value that isn't a DWORD (a theme tool can write one) reads as dark instead of throwing at startup
            return regkey?.GetValue(valueName, 0) is int value && value > 0;
        }

        public static void Initialize()
        {
            UpdateTheme();
            try
            {
                var currentUser = WindowsIdentity.GetCurrent();
                var query = new WqlEventQuery(string.Format("SELECT * FROM RegistryValueChangeEvent WHERE Hive='HKEY_USERS' AND KeyPath='{0}\\\\{1}' AND ValueName='{2}'",
                currentUser.User.Value, PersonalizeKey.Replace("\\", "\\\\"), SysThemeValueName));

                // Kept in a field: a watcher only a local holds can be collected, and theme changes stop arriving
                watcher = new(query);

                watcher.EventArrived += new EventArrivedEventHandler(HandleEvent);

                watcher.Start();
            }
            catch (Exception managementException)
            {
                Debug.WriteLine($"{nameof(SystemTheme)}: " + managementException.Message);
            }
        }

        private static ManagementEventWatcher watcher;

        // Runs on a WMI thread, where an exception (an odd registry value, for example) would end Flylet
        private static void HandleEvent(object sender, EventArrivedEventArgs e)
        {
            try
            {
                UpdateTheme();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"{nameof(SystemTheme)}: " + ex.Message);
            }
        }

        private static void UpdateTheme()
        {
            bool isSystemLightTheme = GetIsSystemLightTheme();
            var args = new SystemThemeChangedEventArgs(isSystemLightTheme);
            SystemThemeChanged?.Invoke(null, args);
        }
    }

    public class SystemThemeChangedEventArgs : EventArgs
    {
        public SystemThemeChangedEventArgs(bool isSystemLightTheme)
        {
            IsSystemLightTheme = isSystemLightTheme;
        }

        public bool IsSystemLightTheme { get; private set; }
    }
}
