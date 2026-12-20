using Flylet.Controls;
using Flylet.Core.Helpers;
using Flylet.Core.Media;
using Flylet.Core.UI;
using Flylet.UI;
using Flylet.UI.Media;
using ModernWpf;
using System.Windows;
using System.Windows.Controls;

namespace Flylet.Helpers
{
    internal class DefaultValuesStore
    {
        #region General

        public const bool AudioModuleEnabled = true;

        public const bool BrightnessModuleEnabled = true;

        public const bool AirplaneModeModuleEnabled = true;

        public const bool LockKeysModuleEnabled = true;

        public const DefaultFlyout PreferredDefaultFlyout = DefaultFlyout.Flylet;

        public static BindablePoint DefaultFlyoutPosition => new(50, 60);

        #endregion

        #region Layout

        public const FlyoutWindowPlacementMode OnScreenFlyoutWindowPlacementMode = FlyoutWindowPlacementMode.Auto;

        public const FlyoutWindowAlignments OnScreenFlyoutWindowAlignment = FlyoutWindowAlignments.Top | FlyoutWindowAlignments.Left;

        public static Thickness OnScreenFlyoutWindowMargin = new(10);

        public const FlyoutWindowExpandDirection OnScreenFlyoutWindowExpandDirection = FlyoutWindowExpandDirection.Auto;

        public const StackingDirection OnScreenFlyoutContentStackingDirection = StackingDirection.Ascending;

        #endregion

        #region Module specific

        #region Audio module related

        public const bool ShowGSMTCInVolumeFlyout = true;

        public const bool ShowVolumeControlInGSMTCFlyout = true;

        #endregion

        #region Lock keys module related

        public const bool LockKeysModule_CapsLockEnabled = true;

        public const bool LockKeysModule_NumLockEnabled = true;

        public const bool LockKeysModule_ScrollLockEnabled = true;

        public const bool LockKeysModule_InsertEnabled = true;

        #endregion

        #endregion

        #region UI

        // Hidden until pointed at: testers found the always-on buttons busy (0.11 survey)
        public const TopBarVisibility DefaultTopBarVisibility = TopBarVisibility.AutoHide;

        public const ElementTheme AppTheme = ElementTheme.Default;

        public const ElementTheme FlyoutTheme = ElementTheme.Default;

        public const int FlyoutTimeout = 2750;

        public static string RecommendedFlyoutTimeout = FlyoutTimeout.ToString();

        public const double FlyoutBackgroundOpacity = 100.0;

        public const bool TrayIconEnabled = true;

        public const bool UseColoredTrayIcon = true;

        public const bool FlyoutAnimationEnabled = true;

        public const bool ShowCardBorder = true;

        public const bool ShowCardShine = false;

        public const bool VolumeMixerExpanded = false;

        public const bool UseLessMemory = false;

        public const SeasonalThemeMode SeasonalThemeMode = Flylet.Core.Helpers.SeasonalThemeMode.Auto;

        public static MediaCardLayout MediaCardLayout => MediaCardLayout.Classic;

        public const int MaxVerticalSessionControlsCount = 1;

        public const Orientation SessionsPanelOrientation = Orientation.Horizontal;

        public const bool UseCustomAccentColor = false;

        public const string CustomAccentColor = "#0078D7";

        public const string SavedColors = "";

        public const VisualizerPreset VisualizerPreset = Flylet.Core.Media.VisualizerPreset.Lively;

        public static readonly VisualizerStyle VisualizerCustomStyle = VisualizerStyle.Lively;

        public const bool UseCustomFlyoutBackgroundColor = false;
        public const bool UseGlass = false;

        public const string CustomFlyoutBackgroundColor = "#222222";

        public const bool UseFlyoutBackgroundImage = false;
        public const int FlyoutBackgroundIntervalMinutes = 0;
        public const bool FlyoutBackgroundShuffle = false;
        public const string FlyoutBackgroundCurrent = "";

        public const double FlyoutBackgroundImageDim = 45.0;

        // 0 is sharp, 100 is very soft; 50 is the look 0.11 shipped with
        public const double FlyoutBackgroundBlur = 50.0;

        // Which part of the photo shows: zoom is 100 (all that fits) and up, the position 0-100 with 50 centered
        public const double FlyoutBackgroundImageZoom = 100.0;

        public const double FlyoutBackgroundImagePositionX = 50.0;

        public const double FlyoutBackgroundImagePositionY = 50.0;

        // How many quarter turns clockwise an animated (GIF) background has been turned
        public const int FlyoutBackgroundAnimationTurns = 0;

        #endregion
    }
}
