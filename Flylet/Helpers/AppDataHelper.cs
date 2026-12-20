using Flylet.Controls;
using Flylet.Core.Helpers;
using Flylet.Core.Media;
using Flylet.Core.UI;
using Flylet.UI;
using Flylet.UI.Media;
using ModernWpf;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Windows.Storage;

namespace Flylet.Helpers
{
    public class AppDataHelper
    {
        #region Methods

        internal static T GetValue<T>(T defaultValue, [CallerMemberName] string propertyName = "")
        {
            try
            {
                if (ApplicationData.Current.LocalSettings.Values.ContainsKey(propertyName))
                {
                    string value = ApplicationData.Current.LocalSettings.Values[propertyName].ToString() ?? string.Empty;

                    if (!string.IsNullOrEmpty(value))
                    {
                        if (typeof(T) == typeof(string))
                        {
                            return (T)(object)value;
                        }
                        else if (typeof(T) == typeof(bool))
                        {
                            if (bool.TryParse(value, out bool result))
                            {
                                return (T)(object)result;
                            }
                        }
                        else if (typeof(T) == typeof(int))
                        {
                            if (int.TryParse(value, out int result))
                            {
                                return (T)(object)result;
                            }
                        }
                        else if (typeof(T) == typeof(double))
                        {
                            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result)
                                || double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
                            {
                                return (T)(object)result;
                            }
                        }
                        else if (typeof(T).IsEnum)
                        {
                            return (T)Enum.Parse(typeof(T), value);
                        }
                        else if (typeof(T) == typeof(BindablePoint))
                        {
                            if (BindablePoint.TryParse(value, out BindablePoint result))
                            {
                                return (T)(object)result;
                            }
                        }
                    }
                }
            }
            catch { }

            return defaultValue;
        }

        internal static void SetValue<T>(T value, [CallerMemberName] string propertyName = "")
        {
            try
            {
                string stringValue = value is double
                    ? ((double)(object)value).ToString("R", CultureInfo.InvariantCulture)
                    : value.ToString();
                ApplicationData.Current.LocalSettings.Values[propertyName] = stringValue;
            }
            catch { }
        }

        internal static async Task ClearAppDataAsync()
        {
            try
            {
                await ApplicationData.Current.ClearAsync();
            }
            catch { }
        }

        internal static void SavePropertyValue(string value, string propertyName = "")
        {
            try
            {
                ApplicationData.Current.LocalSettings.Values[propertyName] = value;
            }
            catch { }
        }

        #endregion

        #region Properties

        #region General

        public static string Language
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        public static bool AudioModuleEnabled
        {
            get => GetValue(DefaultValuesStore.AudioModuleEnabled);
            set => SetValue(value);
        }

        public static bool BrightnessModuleEnabled
        {
            get => GetValue(DefaultValuesStore.BrightnessModuleEnabled);
            set => SetValue(value);
        }

        public static bool AirplaneModeModuleEnabled
        {
            get => GetValue(DefaultValuesStore.AirplaneModeModuleEnabled);
            set => SetValue(value);
        }

        public static bool LockKeysModuleEnabled
        {
            get => GetValue(DefaultValuesStore.LockKeysModuleEnabled);
            set => SetValue(value);
        }

        public static DefaultFlyout DefaultFlyout
        {
            get => GetValue(DefaultValuesStore.PreferredDefaultFlyout);
            set => SetValue(value);
        }

        public static BindablePoint DefaultFlyoutPosition
        {
            get => GetValue(DefaultValuesStore.DefaultFlyoutPosition);
        }

        public static BindablePoint FlyoutPosition
        {
            get => GetValue(DefaultValuesStore.DefaultFlyoutPosition);
        }

        public static string PreferredDisplayMonitorId
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        public static string SettingsWindowPlacement
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        #endregion

        #region Layout

        public static FlyoutWindowPlacementMode OnScreenFlyoutWindowPlacementMode
        {
            get => GetValue(DefaultValuesStore.OnScreenFlyoutWindowPlacementMode);
            set => SetValue(value);
        }

        public static FlyoutWindowAlignments OnScreenFlyoutWindowAlignment
        {
            get => GetValue(DefaultValuesStore.OnScreenFlyoutWindowAlignment);
            set => SetValue(value);
        }

        public static Thickness OnScreenFlyoutWindowMargin
        {
            get => GetValue(DefaultValuesStore.OnScreenFlyoutWindowMargin);
            set => SetValue(value);
        }

        public static FlyoutWindowExpandDirection OnScreenFlyoutWindowExpandDirection
        {
            get => GetValue(DefaultValuesStore.OnScreenFlyoutWindowExpandDirection);
            set => SetValue(value);
        }

        public static StackingDirection OnScreenFlyoutContentStackingDirection
        {
            get => GetValue(DefaultValuesStore.OnScreenFlyoutContentStackingDirection);
            set => SetValue(value);
        }

        #endregion

        #region Module Specific

        #region Audio module related

        public static bool ShowGSMTCInVolumeFlyout
        {
            get => GetValue(DefaultValuesStore.ShowGSMTCInVolumeFlyout);
            set => SetValue(value);
        }

        public static bool ShowVolumeControlInGSMTCFlyout
        {
            get => GetValue(DefaultValuesStore.ShowVolumeControlInGSMTCFlyout);
            set => SetValue(value);
        }

        #endregion

        #region Lock keys module related

        public static bool LockKeysModule_CapsLockEnabled
        {
            get => GetValue(DefaultValuesStore.LockKeysModule_CapsLockEnabled);
            set => SetValue(value);
        }

        public static bool LockKeysModule_NumLockEnabled
        {
            get => GetValue(DefaultValuesStore.LockKeysModule_NumLockEnabled);
            set => SetValue(value);
        }

        public static bool LockKeysModule_ScrollLockEnabled
        {
            get => GetValue(DefaultValuesStore.LockKeysModule_ScrollLockEnabled);
            set => SetValue(value);
        }

        public static bool LockKeysModule_InsertEnabled
        {
            get => GetValue(DefaultValuesStore.LockKeysModule_InsertEnabled);
            set => SetValue(value);
        }

        #endregion

        #endregion

        #region UI

        public static TopBarVisibility TopBarVisibility
        {
            get => GetValue(DefaultValuesStore.DefaultTopBarVisibility);
            set => SetValue(value);
        }

        public static ElementTheme AppTheme
        {
            get => GetValue(DefaultValuesStore.AppTheme);
            set => SetValue(value);
        }

        public static ElementTheme FlyoutTheme
        {
            get => GetValue(DefaultValuesStore.FlyoutTheme);
            set => SetValue(value);
        }

        public static int FlyoutTimeout
        {
            get => GetValue(DefaultValuesStore.FlyoutTimeout);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundOpacity
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundOpacity);
            set => SetValue(value);
        }

        public static bool TrayIconEnabled
        {
            get => GetValue(DefaultValuesStore.TrayIconEnabled);
            set => SetValue(value);
        }

        public static bool UseColoredTrayIcon
        {
            get => GetValue(DefaultValuesStore.UseColoredTrayIcon);
            set => SetValue(value);
        }

        public static bool FlyoutAnimationEnabled
        {
            get => GetValue(DefaultValuesStore.FlyoutAnimationEnabled);
            set => SetValue(value);
        }

        public static bool ShowCardBorder
        {
            get => GetValue(DefaultValuesStore.ShowCardBorder);
            set => SetValue(value);
        }

        public static bool ShowCardShine
        {
            get => GetValue(DefaultValuesStore.ShowCardShine);
            set => SetValue(value);
        }

        public static bool VolumeMixerExpanded
        {
            get => GetValue(DefaultValuesStore.VolumeMixerExpanded);
            set => SetValue(value);
        }

        public static bool UseLessMemory
        {
            get => GetValue(DefaultValuesStore.UseLessMemory);
            set => SetValue(value);
        }

        public static SeasonalThemeMode SeasonalThemeMode
        {
            get => GetValue(DefaultValuesStore.SeasonalThemeMode);
            set => SetValue(value);
        }

        public static MediaCardArt MediaCardArt
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.Art);
            set => SetValue(value);
        }

        public static bool MediaCardShowSource
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.ShowSource);
            set => SetValue(value);
        }

        public static bool MediaCardShowArtist
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.ShowArtist);
            set => SetValue(value);
        }

        public static MediaCardTimeline MediaCardTimeline
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.Timeline);
            set => SetValue(value);
        }

        public static MediaCardControls MediaCardControls
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.Controls);
            set => SetValue(value);
        }

        public static MediaCardShape MediaCardShape
        {
            get => GetValue(DefaultValuesStore.MediaCardLayout.Shape);
            set => SetValue(value);
        }

        public static int MaxVerticalSessionControlsCount
        {
            get => GetValue(DefaultValuesStore.MaxVerticalSessionControlsCount);
            set => SetValue(value);
        }

        public static Orientation SessionsPanelOrientation
        {
            get => GetValue(DefaultValuesStore.SessionsPanelOrientation);
            set => SetValue(value);
        }

        public static bool UseCustomAccentColor
        {
            get => GetValue(DefaultValuesStore.UseCustomAccentColor);
            set => SetValue(value);
        }

        public static string CustomAccentColor
        {
            get => GetValue(DefaultValuesStore.CustomAccentColor);
            set => SetValue(value);
        }

        public static string SavedColors
        {
            get => GetValue(DefaultValuesStore.SavedColors);
            set => SetValue(value);
        }

        public static VisualizerPreset VisualizerPreset
        {
            get => GetValue(DefaultValuesStore.VisualizerPreset);
            set => SetValue(value);
        }

        public static int VisualizerCustomExtras
        {
            get => GetValue((int)DefaultValuesStore.VisualizerCustomStyle.Extras);
            set => SetValue(value);
        }

        public static int VisualizerCustomAmount
        {
            get => GetValue(DefaultValuesStore.VisualizerCustomStyle.Amount);
            set => SetValue(value);
        }

        public static bool UseCustomFlyoutBackgroundColor
        {
            get => GetValue(DefaultValuesStore.UseCustomFlyoutBackgroundColor);
            set => SetValue(value);
        }

        public static bool UseGlass
        {
            get => GetValue(DefaultValuesStore.UseGlass);
            set => SetValue(value);
        }

        public static string CustomFlyoutBackgroundColor
        {
            get => GetValue(DefaultValuesStore.CustomFlyoutBackgroundColor);
            set => SetValue(value);
        }

        /// <summary>
        /// When Flylet first ran, as a round-trip UTC string; empty until set. Drives the rating prompt.
        /// </summary>
        public static string FirstRunUtc
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        /// <summary>
        /// The app version the user last saw the "What's new" note for; empty before 0.12 and on a fresh install.
        /// </summary>
        public static string LastSeenVersion
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        public static int FlyoutsShownCount
        {
            get => GetValue(0);
            set => SetValue(value);
        }

        /// <summary>
        /// True once the Store's rating dialog was shown (rated or dismissed); it's never shown again.
        /// </summary>
        public static bool RatePromptHandled
        {
            get => GetValue(false);
            set => SetValue(value);
        }

        /// <summary>
        /// True once the support card was shown; it's never shown again.
        /// </summary>
        public static bool SupportPromptHandled
        {
            get => GetValue(false);
            set => SetValue(value);
        }

        /// <summary>
        /// When the background last changed, as a round-trip UTC string; empty until set.
        /// </summary>
        public static string FlyoutBackgroundLastChangeUtc
        {
            get => GetValue(string.Empty);
            set => SetValue(value);
        }

        public static int FlyoutBackgroundIntervalMinutes
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundIntervalMinutes);
            set => SetValue(value);
        }

        public static bool FlyoutBackgroundShuffle
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundShuffle);
            set => SetValue(value);
        }

        public static string FlyoutBackgroundCurrent
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundCurrent);
            set => SetValue(value);
        }

        public static bool UseFlyoutBackgroundImage
        {
            get => GetValue(DefaultValuesStore.UseFlyoutBackgroundImage);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundImageDim
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundImageDim);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundBlur
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundBlur);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundImageZoom
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundImageZoom);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundImagePositionX
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundImagePositionX);
            set => SetValue(value);
        }

        public static int FlyoutBackgroundAnimationTurns
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundAnimationTurns);
            set => SetValue(value);
        }

        public static double FlyoutBackgroundImagePositionY
        {
            get => GetValue(DefaultValuesStore.FlyoutBackgroundImagePositionY);
            set => SetValue(value);
        }

        #endregion

        #endregion
    }
}
