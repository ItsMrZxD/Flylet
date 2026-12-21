using Flylet.Core.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Management;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using static Flylet.Core.Interop.NativeMethods;

namespace Flylet.Core.Display
{
    public class BrightnessManager
    {
        private BrightnessWatcher brightnessWatcher;
        private byte[] validWMIBrightnessLevels;

        public bool HasInitialized { get; private set; } = false;

        public BrightnessController DefaultBrightnessController { get; private set; }

        public static BrightnessManager Instance { get; private set; }

        public ObservableCollection<BrightnessController> BrightnessControllers { get; } = new();

        private BrightnessManager()
        {
            validWMIBrightnessLevels = GetValidWMIBrightnessLevels();

            StartWatcherIfSupported();

            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
            //BrightnessControllers.Add(new MockBrightnessController());
        }

        private void StartWatcherIfSupported()
        {
            if (!AreWMIMethodsSupported())
                return;

            if (brightnessWatcher == null)
            {
                brightnessWatcher = new();
                brightnessWatcher.Changed += BrightnessWatcher_Changed;
            }

            // Starting a watcher that's already running is a no-op
            brightnessWatcher.Start();
        }

        public static void Initialize()
        {
            Instance ??= new();

            Instance.InitializeImpl();
        }

        private void InitializeImpl()
        {
            if (!HasInitialized)
            {
                HasInitialized = true;

                // Suspend stopped it when the module was turned off; the constructor only starts it once
                StartWatcherIfSupported();

                foreach (var displayMonitor in DisplayManager.Instance.DisplayMonitors)
                {
                    MakeBrightnessControllersForDisplayMonitor(displayMonitor);
                }
            }
        }

        public static void Suspend()
        {
            if (Instance == null)
                return;

            foreach (BrightnessController brightnessController in Instance.BrightnessControllers)
            {
                if (brightnessController is not BuiltInDisplayBrightnessController)
                    brightnessController.Dispose();
            }
            Instance.BrightnessControllers.Clear();

            if (Instance.brightnessWatcher != null)
            {
                Instance.brightnessWatcher.Stop();
            }

            Instance.HasInitialized = false;
        }

        private long nextRecoveryTick;
        private const long RecoveryIntervalMs = 5000;

        private int isRecovering;

        /// <summary>
        /// Called as the flyout opens. If no display has a slider, looks again instead of showing an empty card.
        /// </summary>
        /// <remarks>
        /// Two things can leave the list empty for good: Windows' brightness service not being ready yet when Flylet
        /// starts with Windows, and a built-in display that isn't recognised as internal. Both are checked again here,
        /// at most every few seconds. The WMI query and the DDC/CI probes can take seconds when nothing answers, so
        /// they run on a background thread and the flyout opens at once; a slider found shows up when they finish.
        /// </remarks>
        public static void RecoverMissingControllers()
        {
            var self = Instance;
            if (self == null || !self.HasInitialized || self.BrightnessControllers.Count > 0)
                return;

            // Compared as "not before", not as a difference: the old now - long.MinValue overflowed to a negative
            // number, so this always returned and the slider never came back (found with tools/fake-laptop.ps1)
            long now = Environment.TickCount64;
            if (now < self.nextRecoveryTick)
                return;

            var dispatcher = Application.Current?.Dispatcher;
            var monitors = DisplayManager.Instance?.DisplayMonitors?.ToList();
            if (dispatcher == null || monitors == null || Interlocked.Exchange(ref self.isRecovering, 1) == 1)
                return;

            self.nextRecoveryTick = now + RecoveryIntervalMs;

            // The first read, at startup, may have come before WMI was ready
            bool readLevels = !self.AreWMIMethodsSupported();

            Task.Run(() =>
            {
                try
                {
                    byte[] levels = readLevels ? self.GetValidWMIBrightnessLevels() : null;

                    var found = new List<BrightnessController>();
                    foreach (var displayMonitor in monitors)
                    {
                        if (displayMonitor.IsInBuilt)
                            continue;

                        var controllers = CreateBrightnessControllersForDisplayMonitor(displayMonitor);
                        if (controllers != null)
                            found.AddRange(controllers);
                    }

                    dispatcher.BeginInvoke(() => self.FinishRecovery(levels, monitors, found));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"{nameof(BrightnessManager)}: {ex.Message}");
                }
                finally
                {
                    Interlocked.Exchange(ref self.isRecovering, 0);
                }
            });
        }

        /// <summary>
        /// The UI-thread half of <see cref="RecoverMissingControllers"/>: adds what the background look found.
        /// </summary>
        private void FinishRecovery(byte[] levels, List<DisplayMonitor> monitors, List<BrightnessController> found)
        {
            // The module was turned off, or another path found a slider, while the look ran
            if (!HasInitialized || BrightnessControllers.Count > 0)
            {
                foreach (var controller in found)
                {
                    controller.Dispose();
                }
                return;
            }

            if (levels != null && levels.Length > 0 && !AreWMIMethodsSupported())
            {
                validWMIBrightnessLevels = levels;
                StartWatcherIfSupported();
            }

            foreach (var displayMonitor in monitors)
            {
                if (displayMonitor.IsInBuilt)
                    MakeDefaultBrightnessController(displayMonitor);
            }

            foreach (var controller in found)
            {
                BrightnessControllers.Add(controller);
            }

            // Windows offers a WMI brightness control only for a panel it can dim itself, so if one is there and
            // nothing else was found, the built-in display wasn't recognised as internal: give it the slider
            if (BrightnessControllers.Count == 0 && AreWMIMethodsSupported())
            {
                var target = DisplayManager.Instance?.PrimaryDisplayMonitor ?? monitors.FirstOrDefault();
                if (target != null)
                {
                    MakeDefaultBrightnessController(target);
                }
            }
        }

        private int isRefreshing;

        /// <summary>
        /// External monitors don't report brightness changes, so re-read them (over DDC/CI, on a
        /// background thread) when the flyout opens. The built-in display has its own WMI watcher.
        /// </summary>
        public static void RefreshExternalBrightness()
        {
            if (Instance == null || !Instance.HasInitialized)
                return;

            var controllers = Instance.BrightnessControllers.OfType<ExternalDisplayBrightnessController>().ToArray();
            if (controllers.Length == 0 || Interlocked.Exchange(ref Instance.isRefreshing, 1) == 1)
                return;

            var dispatcher = Application.Current.Dispatcher;
            Task.Run(() =>
            {
                try
                {
                    foreach (var controller in controllers)
                    {
                        if (controller.TryReadBrightness(out double value, out int version))
                        {
                            dispatcher.BeginInvoke(() => controller.ApplyReadBrightness(value, version));
                        }
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref Instance.isRefreshing, 0);
                }
            });
        }

        private void MakeDefaultBrightnessController(DisplayMonitor displayMonitor)
        {
            if (AreWMIMethodsSupported())
            {
                DefaultBrightnessController ??= new BuiltInDisplayBrightnessController(Instance.validWMIBrightnessLevels);
                DefaultBrightnessController.AssociatedDisplayMonitor = displayMonitor;
                if (!BrightnessControllers.Contains(DefaultBrightnessController))
                {
                    BrightnessControllers.Add(DefaultBrightnessController);
                }
            }
        }

        private static BrightnessController[] CreateBrightnessControllersForDisplayMonitor(DisplayMonitor displayMonitor)
        {
            List<BrightnessController> brightnessControllers = new();

#if FAKE_LAPTOP
            // A laptop with nothing plugged in: its own screen doesn't answer DDC/CI
            if (FakeLaptopPanel.IsOn)
            {
                FakeLaptopPanel.Log($"DDC/CI asked for {displayMonitor.DeviceName}: no answer");
                return null;
            }
#endif

            uint physicalMonitorsCount = 0;
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(displayMonitor.HMonitor, ref physicalMonitorsCount))
            {
                return null;
            }

            var physicalMonitors = new PHYSICAL_MONITOR[physicalMonitorsCount];
            if (!GetPhysicalMonitorsFromHMONITOR(displayMonitor.HMonitor, physicalMonitorsCount, physicalMonitors))
            {
                return null;
            }

            foreach (var physicalMonitor in physicalMonitors)
            {
                uint minValue = 0, currentValue = 0, maxValue = 0;
                if (!GetMonitorBrightness(physicalMonitor.hPhysicalMonitor, ref minValue, ref currentValue, ref maxValue))
                {
                    DestroyPhysicalMonitor(physicalMonitor.hPhysicalMonitor);
                    continue;
                }

                MonitorInfo info = new()
                {
                    Handle = physicalMonitor.hPhysicalMonitor,
                    MinValue = minValue,
                    CurrentValue = currentValue,
                    MaxValue = maxValue,
                };

                brightnessControllers.Add(new ExternalDisplayBrightnessController(info, displayMonitor));
            }

            if (brightnessControllers.Count == 0)
                return null;

            return brightnessControllers.ToArray();
        }

        internal static void DisposeBrightnessControllerForDisplayMonitor(DisplayMonitor displayMonitor)
        {
            if (Instance == null || !Instance.HasInitialized)
                return;

            var brightnessControllers = Instance.BrightnessControllers.Where(
                x => x is ExternalDisplayBrightnessController ex && ex.AssociatedDisplayMonitor == displayMonitor).ToList();

            if (brightnessControllers != null)
            {
                foreach (var brightnessController in brightnessControllers)
                {
                    brightnessController.Dispose();
                    Instance.BrightnessControllers.Remove(brightnessController);
                }
            }
        }

        internal static void MakeBrightnessControllersForDisplayMonitor(DisplayMonitor displayMonitor)
        {
            if (Instance == null || !Instance.HasInitialized)
                return;

            if (displayMonitor.IsInBuilt)
            {
                Instance.MakeDefaultBrightnessController(displayMonitor);
                return;
            }

            DisposeBrightnessControllerForDisplayMonitor(displayMonitor);

            var brightnessControllers = CreateBrightnessControllersForDisplayMonitor(displayMonitor);

            if (brightnessControllers != null)
            {
                foreach (var brightnessController in brightnessControllers)
                {
                    Instance.BrightnessControllers.Add(brightnessController);
                }
            }
        }

        private bool AreWMIMethodsSupported()
        {
            return validWMIBrightnessLevels.Length > 0;
        }

        private byte[] GetValidWMIBrightnessLevels()
        {
            byte[] brightnessLevels = Array.Empty<byte>();

#if FAKE_LAPTOP
            if (FakeLaptopPanel.IsOn)
                return FakeLaptopPanel.Levels;
#endif

            try
            {
                var s = new ManagementScope("root\\WMI");
                var q = new SelectQuery("WmiMonitorBrightness");
                using var mos = new ManagementObjectSearcher(s, q);
                using var moc = mos.Get();

                foreach (ManagementObject managementObject in moc)
                {
                    brightnessLevels = (byte[])managementObject.GetPropertyValue("Level");
                    break;
                }
            }
            catch { }

            return brightnessLevels;
        }

        private void BrightnessWatcher_Changed(object sender, BrightnessChangedEventArgs e)
        {
            // Runs on a WMI thread. Application.Current is null (or its dispatcher is shutting down) while
            // Flylet exits, and Invoke from there throws; BeginInvoke also keeps this thread from waiting on the UI
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null || dispatcher.HasShutdownStarted)
                return;

            try
            {
                dispatcher.BeginInvoke(() =>
                {
                    if (DefaultBrightnessController != null)
                        DefaultBrightnessController.UpdateBrightness(e.NewValue);
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"{nameof(BrightnessManager)}: {ex.Message}");
            }
        }
    }
}
