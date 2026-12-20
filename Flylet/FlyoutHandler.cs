using CommunityToolkit.Mvvm.ComponentModel;
using Flylet.AppLifecycle;
using Flylet.Core.Display;
using Flylet.Core.Interop;
using Flylet.Core.UI;
using Flylet.Core.Utilities;
using Flylet.Helpers;
using Flylet.Interop;
using Flylet.UI;
using Flylet.UI.Media;
using Flylet.Views;
using Flylet.Workarounds;
using ModernWpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using static Flylet.Core.Interop.NativeMethods;

namespace Flylet
{
    public class FlyoutHandler : ObservableObject
    {
        public static event EventHandler Initialized;

        private bool _isPreferredMonitorChanging;
        private bool _savePreferredMonitor = true;

        private List<FlyoutHelperBase> flyoutHelpers = new();
        private AirplaneModeWatcher airplaneModeWatcher = new();
        private FlyoutTriggerData prevTriggerData;
        private volatile bool isSessionLocked;

        #region Properties

        public static FlyoutHandler Instance { get; set; }

        public static bool HasInitialized { get; private set; }

        public KeyboardHook KeyboardHook { get; private set; }

        public FlyoutWindow OnScreenFlyoutWindow { get; set; }

        public FlyoutView OnScreenFlyoutView { get; set; }

        public SettingsWindow SettingsWindow { get; set; }

        public UIManager UIManager { get; set; }

        public AudioFlyoutHelper AudioFlyoutHelper { get; set; }

        public AirplaneModeFlyoutHelper AirplaneModeFlyoutHelper { get; set; }

        public LockKeysFlyoutHelper LockKeysFlyoutHelper { get; set; }

        public BrightnessFlyoutHelper BrightnessFlyoutHelper { get; set; }

        private DefaultFlyout defaultFlyout = DefaultValuesStore.PreferredDefaultFlyout;

        public DefaultFlyout DefaultFlyout
        {
            get => defaultFlyout;
            set
            {
                if (SetProperty(ref defaultFlyout, value))
                {
                    OnDefaultFlyoutChanged();
                }
            }
        }

        private BindablePoint defaultFlyoutPosition;

        public BindablePoint DefaultFlyoutPosition
        {
            get => defaultFlyoutPosition;
            private set
            {
                defaultFlyoutPosition = value;
                defaultFlyoutPosition.ValueChanged += (s, _) =>
                {
                    AppDataHelper.SavePropertyValue(s.ToString(), nameof(AppDataHelper.DefaultFlyoutPosition));
                };
            }
        }

        private DisplayMonitor onScreenFlyoutPreferredMonitor;

        public DisplayMonitor OnScreenFlyoutPreferredMonitor
        {
            get => onScreenFlyoutPreferredMonitor;
            set
            {
                if (SetProperty(ref onScreenFlyoutPreferredMonitor, value))
                {
                    if (HasInitialized)
                    {
                        if (!_isPreferredMonitorChanging)
                            MoveFlyoutToAnotherMonitor();

                        if (_savePreferredMonitor)
                            AppDataHelper.PreferredDisplayMonitorId = value.DeviceId;
                    }
                }
            }
        }

        private bool runAtStartup;

        public bool RunAtStartup
        {
            get => runAtStartup;
            set
            {
                if (SetProperty(ref runAtStartup, value))
                {
                    OnRunAtStartupChanged();
                }
            }
        }

        #endregion

        public void Initialize()
        {
            DisplayManager.Initialize();
            var preferredDisplayMonitorId = AppDataHelper.PreferredDisplayMonitorId;

            UIManager = new UIManager();
            UIManager.Initialize();

            CreateOnScreenFlyoutWindow();

            CreateWndProc();

            RenderLoopFix.Initialize();

            NativeFlyoutHandler.Instance.NativeFlyoutShown += (_, _) => OnNativeFlyoutShown();
            KeyboardHook = new KeyboardHook();

            #region App Data

            var adEnabled = AppDataHelper.AudioModuleEnabled;
            var apmdEnabled = AppDataHelper.AirplaneModeModuleEnabled;
            var lkkyEnabled = AppDataHelper.LockKeysModuleEnabled;
            var brEnabled = AppDataHelper.BrightnessModuleEnabled;

            DefaultFlyout = AppDataHelper.DefaultFlyout;

            DefaultFlyoutPosition = AppDataHelper.DefaultFlyoutPosition;

            if (DisplayManager.Instance.DisplayMonitors
                .Any(x => x.DeviceId == preferredDisplayMonitorId))
            {
                OnScreenFlyoutPreferredMonitor = DisplayManager.Instance.DisplayMonitors
                    .First(x => x.DeviceId == preferredDisplayMonitorId);
            }
            else
            {
                OnScreenFlyoutPreferredMonitor = DisplayManager.Instance.PrimaryDisplayMonitor;
                if (onScreenFlyoutPreferredMonitor.Bounds.Contains(flyoutPosition.ToPoint()))
                {
                    AlignFlyout(flyoutPosition);
                }
                else { AlignFlyout(); }
            }

            async void getStartupStatus()
            {
                RunAtStartup = await StartupHelper.GetRunAtStartupEnabled();
            }

            getStartupStatus();

            #endregion

            #region Initiate Helpers

            AudioFlyoutHelper = new AudioFlyoutHelper() { IsEnabled = adEnabled };
            AirplaneModeFlyoutHelper = new AirplaneModeFlyoutHelper() { IsEnabled = apmdEnabled };
            LockKeysFlyoutHelper = new LockKeysFlyoutHelper() { IsEnabled = lkkyEnabled };
            BrightnessFlyoutHelper = new BrightnessFlyoutHelper() { IsEnabled = brEnabled };

            flyoutHelpers.Add(AudioFlyoutHelper);
            flyoutHelpers.Add(AirplaneModeFlyoutHelper);
            flyoutHelpers.Add(LockKeysFlyoutHelper);
            flyoutHelpers.Add(BrightnessFlyoutHelper);

            foreach (var flyoutHelper in flyoutHelpers)
            {
                flyoutHelper.ShowFlyoutRequested += ShowFlyout;
            }

            #endregion

            HasInitialized = true;
            RatePromptHelper.Initialize();
            Initialized?.Invoke(this, EventArgs.Empty);

            DisplayManager.Instance.DisplayUpdated += Instance_DisplayUpdated;
            airplaneModeWatcher.Changed += AirplaneModeWatcher_Changed;
            airplaneModeWatcher.Start();

            // Flylet's flyout window can't draw above the lock screen, so while the PC is locked
            // the Windows flyout is left alone; hiding it there would leave no volume feedback.
            Microsoft.Win32.SystemEvents.SessionSwitch += (_, e) =>
            {
                if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock)
                    isSessionLocked = true;
                else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock)
                    isSessionLocked = false;
            };
        }

        private void AirplaneModeWatcher_Changed(object sender, AirplaneModeChangedEventArgs e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                FlyoutTriggerData triggerData = new()
                {
                    TriggerType = FlyoutTriggerType.AirplaneMode,
                    Data = e.IsEnabled
                };

                ProcessFlyoutTrigger(triggerData);
            });
        }

        private void Instance_DisplayUpdated(object sender, EventArgs e)
        {
            if (!DisplayManager.Instance.DisplayMonitors.Any(x => x == onScreenFlyoutPreferredMonitor))
            {
                _savePreferredMonitor = false;
                OnScreenFlyoutPreferredMonitor = DisplayManager.Instance.PrimaryDisplayMonitor;
                AlignFlyout();
                _savePreferredMonitor = true;
            }
        }

        private FlyoutGlass onScreenFlyoutGlass;

        private void CreateOnScreenFlyoutWindow()
        {
            OnScreenFlyoutView = new()
            {
                FlyoutTopBar = new()
            };

            ZBandID zbid = ZBandID.Default;

            using (var proc = Process.GetCurrentProcess())
            {
                var isImmersive = IsImmersiveProcess(proc.Handle);
                var hasUiAccess = HasUiAccessProcess(proc.Handle);

                zbid = isImmersive ? ZBandID.AboveLockUX : (hasUiAccess ? ZBandID.UIAccess : ZBandID.Desktop);
            }

            var flyoutWindow = new FlyoutWindow()
            {
                Activatable = false,
                Content = OnScreenFlyoutView,
                ZBandID = zbid,
                FlyoutWindowType = FlyoutWindowType.OnScreen,
                Offset = UIManager.FlyoutShadowMargin,
                IsTimeoutEnabled = true,
            };

            UIManager.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(UIManager.IsFlyoutPinned))
                    OnFlyoutPinnedChanged();
            };

            flyoutWindow.DragMoved += (s, e) =>
            {
                SaveOnScreenFlyoutPosition();
                UpdatePreferredMonitor();
            };

            OnScreenFlyoutWindow = flyoutWindow;
            onScreenFlyoutGlass = new FlyoutGlass(flyoutWindow, UIManager);
            UpdateTimelinesOnScreen();
            flyoutWindow.IsVisibleChanged += (_, e) =>
            {
                UpdateTimelinesOnScreen();
                if (e.NewValue is false)
                {
                    UIManager.OnFlyoutHidden();
                    SupportPromptHelper.OnFlyoutHidden(UIManager.WhatsNewShownThisRun);
                }
            };

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.PlacementModeProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.OnScreenFlyoutWindowPlacementMode)),
                Mode = BindingMode.TwoWay
            });

            flyoutPosition = AppDataHelper.FlyoutPosition;

            AlignFlyout(flyoutPosition);

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.PreferredDisplayMonitorProperty, new Binding()
            {
                Source = this,
                Path = new PropertyPath(nameof(OnScreenFlyoutPreferredMonitor)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, ThemeManager.RequestedThemeProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.ActualFlyoutTheme)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.TimeoutProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.FlyoutTimeout)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.AlignmentProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.OnScreenFlyoutWindowAlignment)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.MarginProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.OnScreenFlyoutWindowMargin)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.ExpandDirectionProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.OnScreenFlyoutWindowExpandDirection)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.FlyoutAnimationEnabledProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.FlyoutAnimationEnabled)),
                Mode = BindingMode.OneWay
            });

            BindingOperations.SetBinding(flyoutWindow, FlyoutWindow.UseSoftwareRenderingProperty, new Binding()
            {
                Source = UIManager,
                Path = new PropertyPath(nameof(UIManager.UseLessMemory)),
                Mode = BindingMode.OneWay
            });
        }

        private void OnNativeFlyoutShown()
        {
            if (isSessionLocked)
            {
                NativeFlyoutHandler.Instance.ShowNativeFlyout();
                return;
            }

            if (DefaultFlyout == DefaultFlyout.Flylet)
            {
                if (Handled())
                    NativeFlyoutHandler.Instance.HideNativeFlyout();

                if (prevTriggerData != null
                    && !prevTriggerData.IsExpired)
                {
                    prevTriggerData.IsExpired = true;
                    return;
                }

                // When the native flyout is triggered by some factors
                // that are neither ShellHook messages or airplane mode changes
                // (that implies the native flyout is triggered by
                // either touchpad gestures or audio device buttons),
                // we show the volume flyout as a fallback.
                // Only volume flyout is shown as a fallback
                // because other triggers are always detected perfectly.
                ProcessFlyoutTrigger(new()
                {
                    TriggerType = FlyoutTriggerType.Volume,
                    IsExpired = true
                });
            }
            else if (DefaultFlyout == DefaultFlyout.None)
            {
                NativeFlyoutHandler.Instance.HideNativeFlyout();
            }
            else
            {
                NativeFlyoutHandler.Instance.ShowNativeFlyout();
            }
        }

        internal void ProcessFlyoutTrigger(FlyoutTriggerData triggerData = null)
        {
            Debug.WriteLine("Rattled!");
            triggerData ??= prevTriggerData ?? new();

            bool canHandle = false;
            FlyoutHelperBase flyoutHelper = null;

            foreach (var helper in flyoutHelpers)
            {
                canHandle = helper.CanHandleNativeOnScreenFlyout(triggerData);
                if (canHandle)
                {
                    flyoutHelper = helper;
                    break;
                }
            }

            if (canHandle && flyoutHelper != null)
            {
                ShowFlyout(flyoutHelper);
            }

            prevTriggerData = triggerData;
        }

        /// <summary>
        /// Whether a flyout helper is enabled and actually usable. Airplane mode's saved preference stays
        /// untouched even with no radios present, so a driver that hasn't loaded yet at startup can't
        /// permanently overwrite the user's choice; it's just not usable until radios are detected.
        /// </summary>
        private static bool IsEffectivelyEnabled(FlyoutHelperBase helper)
        {
            return helper.IsEnabled && (helper is not AirplaneModeFlyoutHelper airplaneModeHelper || airplaneModeHelper.HasRadios);
        }

        private void ShowFlyout(FlyoutHelperBase helper)
        {
            if (DefaultFlyout != DefaultFlyout.Flylet || !IsEffectivelyEnabled(helper) || isSessionLocked)
            {
                return;
            }

            OnScreenFlyoutWindow.StopCloseTimer();

            NativeFlyoutHandler.Instance.VerifyNativeFlyoutCreated();

            if (helper.AlwaysHandleDefaultFlyout)
            {
                NativeFlyoutHandler.Instance.HideNativeFlyout();
            }

            if (!OnScreenFlyoutWindow.IsOpen || OnScreenFlyoutView.FlyoutHelper != helper)
            {
                helper.OnFlyoutOpening();
                RatePromptHelper.CountFlyoutShown();
            }

            OnScreenFlyoutView.FlyoutHelper = helper;
            OnScreenFlyoutWindow.IsOpen = true;
            OnScreenFlyoutWindow.StartCloseTimer();
            UpdatePinnedReturn(helper);
        }

        #region Pinned flyout

        // While pinned, a 1 s check watches for fullscreen apps: the flyout draws above everything,
        // so it steps aside (and hides on its timeout again) until the fullscreen app is gone
        private DispatcherTimer pinnedFullscreenTimer;
        private bool pinnedFullscreenActive;
        private bool hiddenForFullscreen;

        // While pinned, another flyout (lock keys, brightness...) shows for one timeout, then the flyout goes
        // back to the one that was pinned
        private FlyoutHelperBase pinnedHelper;
        private DispatcherTimer pinnedReturnTimer;

        private void UpdatePinnedReturn(FlyoutHelperBase shown)
        {
            pinnedReturnTimer?.Stop();
            if (!UIManager.IsFlyoutPinned || pinnedHelper == null || shown == pinnedHelper)
                return;

            if (pinnedReturnTimer == null)
            {
                pinnedReturnTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher);
                pinnedReturnTimer.Tick += (_, __) => ReturnToPinnedFlyout();
            }
            pinnedReturnTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(500, UIManager.FlyoutTimeout));
            pinnedReturnTimer.Start();
        }

        private void ReturnToPinnedFlyout()
        {
            pinnedReturnTimer.Stop();
            var helper = pinnedHelper;
            if (!UIManager.IsFlyoutPinned || helper == null || OnScreenFlyoutView.FlyoutHelper == helper
                || !IsEffectivelyEnabled(helper))
                return;

            if (OnScreenFlyoutWindow.IsOpen)
                helper.OnFlyoutOpening();
            OnScreenFlyoutView.FlyoutHelper = helper;
        }

        private void OnFlyoutPinnedChanged()
        {
            pinnedReturnTimer?.Stop();
            pinnedHelper = UIManager.IsFlyoutPinned ? OnScreenFlyoutView.FlyoutHelper : null;

            if (UIManager.IsFlyoutPinned)
            {
                pinnedFullscreenActive = false;
                hiddenForFullscreen = false;
                OnScreenFlyoutWindow.IsTimeoutEnabled = false;
                OnScreenFlyoutWindow.StopCloseTimer();

                pinnedFullscreenTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background,
                    (_, __) => CheckPinnedFullscreen(), Dispatcher.CurrentDispatcher);
                pinnedFullscreenTimer.Start();
            }
            else
            {
                pinnedFullscreenTimer?.Stop();
                pinnedFullscreenActive = false;
                hiddenForFullscreen = false;
                OnScreenFlyoutWindow.IsTimeoutEnabled = true;
            }
        }

        private void CheckPinnedFullscreen()
        {
            // Never hide the flyout in the middle of a drag
            if (OnScreenFlyoutWindow.IsDragMoving)
                return;

            bool fullscreen = IsWindowFullscreen();
            if (fullscreen == pinnedFullscreenActive)
                return;

            pinnedFullscreenActive = fullscreen;
            if (fullscreen)
            {
                // Behave like an unpinned flyout while the fullscreen app runs
                OnScreenFlyoutWindow.IsTimeoutEnabled = true;
                if (OnScreenFlyoutWindow.IsOpen)
                {
                    hiddenForFullscreen = true;
                    OnScreenFlyoutWindow.IsOpen = false;
                }
            }
            else
            {
                OnScreenFlyoutWindow.IsTimeoutEnabled = false;
                OnScreenFlyoutWindow.StopCloseTimer();
                if (hiddenForFullscreen || OnScreenFlyoutWindow.IsOpen)
                {
                    hiddenForFullscreen = false;
                    OnScreenFlyoutWindow.IsOpen = true;
                }
            }
        }

        #endregion

        private bool Handled()
        {
            if (OnScreenFlyoutView.FlyoutHelper is FlyoutHelperBase helper)
            {
                bool canHandle = helper.AlwaysHandleDefaultFlyout && IsEffectivelyEnabled(helper);
                bool shouldHandle = OnScreenFlyoutWindow.IsOpen;
                return canHandle && shouldHandle;
            }
            return false;
        }

        private void OnDefaultFlyoutChanged()
        {
            if (defaultFlyout != DefaultFlyout.Flylet)
            {
                OnScreenFlyoutWindow.IsOpen = false;
            }
            if (defaultFlyout != DefaultFlyout.WindowsDefault)
            {
                NativeFlyoutHandler.Instance.HideNativeFlyout();
            }

            AppDataHelper.DefaultFlyout = defaultFlyout;
        }

        private void OnRunAtStartupChanged()
        {
            StartupHelper.SetRunAtStartupEnabled(runAtStartup);
        }

        private void CreateWndProc()
        {
            ShellMessageHookHandler shellHook = new();
            var hookManager = WndProcHookManager.GetForBandWindow(OnScreenFlyoutWindow);
            hookManager.RegisterHookHandler(shellHook);

            var displayManager = DisplayManager.Instance;
            hookManager.RegisterHookHandlerForMessage((uint)WindowMessage.WM_SETTINGCHANGE, displayManager);
            hookManager.RegisterHookHandlerForMessage((uint)WindowMessage.WM_DISPLAYCHANGE, displayManager);

            OnScreenFlyoutWindow.CreateWindow();

            hookManager.RegisterCallbackForMessage((uint)WindowMessage.WM_QUERYENDSESSION,
                (_, _, _, _) =>
                {
                    RelaunchHelper.RegisterApplicationRestart(
                        JumpListHelper.arg_appupdated,
                        RelaunchHelper.RestartFlags.RESTART_NO_CRASH |
                        RelaunchHelper.RestartFlags.RESTART_NO_HANG |
                        RelaunchHelper.RestartFlags.RESTART_NO_REBOOT);

                    AppLifecycleManager.PrepareToDie();

                    // TRUE: Flylet agrees to end. The old 0 (FALSE) asked Windows to stop the shutdown or the
                    // Store update, which can bring up "Flylet is preventing shutdown"
                    return (IntPtr)1;
                });

            hookManager.RegisterCallbackForMessage((uint)WindowMessage.WM_DWMCOLORIZATIONCOLORCHANGED,
                (_, _, _, _) =>
                {
                    UIManager.QueueSystemAccentColorRefresh();
                    return IntPtr.Zero;
                });
        }

        private void MoveFlyoutToAnotherMonitor()
        {
            if (OnScreenFlyoutWindow.PlacementMode != FlyoutWindowPlacementMode.Manual)
                return;

            var currentMonitor = DisplayManager.Instance
                .GetDisplayMonitorFromPoint(flyoutPosition.ToPoint());
            var currentPos = flyoutPosition.ToPoint();
            var currentMonitorPos = currentMonitor.Bounds.TopLeft;
            currentPos.Offset(-currentMonitorPos.X, -currentMonitorPos.Y);
            var toMonitorPos = onScreenFlyoutPreferredMonitor.Bounds.TopLeft;
            currentPos.Offset(toMonitorPos.X, toMonitorPos.Y);

            AlignFlyout(currentPos, true, false);
        }

        private BindablePoint flyoutPosition;

        public void AlignFlyout(BindablePoint toPos = null)
        {
            toPos ??= DefaultFlyoutPosition;

            AlignFlyout(toPos.ToPoint(), toPos != flyoutPosition);
        }

        private void AlignFlyout(Point toPos, bool savePos = true, bool updateMonitor = true)
        {
            OnScreenFlyoutWindow.Left = toPos.X;
            OnScreenFlyoutWindow.Top = toPos.Y;

            if (OnScreenFlyoutWindow.PlacementMode == FlyoutWindowPlacementMode.Manual)
                OnScreenFlyoutWindow.AlignToPosition();

            if (savePos)
            {
                SaveOnScreenFlyoutPosition();
            }
            if (updateMonitor)
            {
                UpdatePreferredMonitor();
            }
        }

        private void SaveOnScreenFlyoutPosition()
        {
            flyoutPosition.X = OnScreenFlyoutWindow.Left;
            flyoutPosition.Y = OnScreenFlyoutWindow.Top;

            AppDataHelper.SavePropertyValue(flyoutPosition.ToString(), nameof(AppDataHelper.FlyoutPosition));
        }

        private void UpdatePreferredMonitor()
        {
            if (OnScreenFlyoutWindow.PlacementMode != FlyoutWindowPlacementMode.Manual)
                return;

            _isPreferredMonitorChanging = true;
            OnScreenFlyoutPreferredMonitor = DisplayManager.Instance
                .GetDisplayMonitorFromPoint(flyoutPosition.ToPoint());
            _isPreferredMonitorChanging = false;
        }

        public static void SafelyExitApplication()
        {
            NativeFlyoutHandler.Instance.ShowNativeFlyout();
            Environment.Exit(0);
        }

        /// <summary>
        /// Media timelines only tick while one can be seen: the flyout is open, or Settings (with its media card
        /// preview) is open and not minimized.
        /// </summary>
        private void UpdateTimelinesOnScreen()
        {
            bool flyout = OnScreenFlyoutWindow?.IsVisible == true;
            bool settings = SettingsWindow?.IsVisible == true && SettingsWindow.WindowState != WindowState.Minimized;
            Flylet.Core.Media.Control.TimelineController.IsOnScreen = flyout || settings;
        }

        public static void ShowSettingsWindow()
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (Instance.SettingsWindow == null)
                {
                    Instance.SettingsWindow = new SettingsWindow();
                    // Its media card preview has a timeline too
                    Instance.SettingsWindow.IsVisibleChanged += (_, __) => Instance.UpdateTimelinesOnScreen();
                    Instance.SettingsWindow.StateChanged += (_, __) => Instance.UpdateTimelinesOnScreen();
                }
                Instance.SettingsWindow.Show();
                Instance.SettingsWindow.Activate();
                Instance.SettingsWindow.Focus();

                // The user is in Settings, engaged with the app: a good moment to ask for a rating
                RatePromptHelper.TryPrompt(Instance.SettingsWindow);
            });
        }
    }

    public enum DefaultFlyout
    {
        WindowsDefault = 0,
        Flylet = 1,
        None = 2
    }
}
