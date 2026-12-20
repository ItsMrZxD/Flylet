using Microsoft.Win32;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Flylet.Workarounds
{
    /// <summary>
    /// Temporary workaround for WM_PAINT Storm issue - #12
    /// </summary>
    internal class RenderLoopFix
    {
        public static void Initialize()
        {
            SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        }

        private static void SystemEvents_SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            ApplyFix();
        }

        private static void SystemEvents_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            ApplyFix();
        }

        public static void ApplyFix()
        {
            // SystemEvents can call from its own thread, and the window may only be touched on the UI thread
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted)
                return;

            if (!dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(ApplyFix);
                return;
            }

            if (FlyoutHandler.HasInitialized)
            {
                var flyoutWindow = FlyoutHandler.Instance.OnScreenFlyoutWindow;
                flyoutWindow?.Show();

                Task.Run(() =>
                {
                    Thread.Sleep(1000);

                    // Flylet may be closing by now (sign-out, shutdown): an error here would end it
                    try
                    {
                        var d = Application.Current?.Dispatcher;
                        if (d == null || d.HasShutdownStarted)
                            return;

                        d.BeginInvoke(() =>
                        {
                            if (flyoutWindow != null && !flyoutWindow.IsOpen)
                            {
                                flyoutWindow.Hide();
                            }
                        });
                    }
                    catch { }
                });
            }
        }

        ~RenderLoopFix()
        {
            SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
            SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        }
    }
}
