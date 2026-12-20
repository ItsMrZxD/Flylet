using Flylet.Helpers;
using Flylet.UI;
using ModernWpf;
using System;
using System.Collections;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Flylet
{
    public partial class SettingsWindow : Window
    {
        private const string ChristmasBackgroundKey = "ApplicationPageBackgroundThemeBrush";

        private static readonly Lazy<ResourceDictionary> ChristmasResources =
            new(() => new ResourceDictionary { Source = new Uri("/Styles/ChristmasTheme.xaml", UriKind.Relative) });

        private bool _isActive;
        private bool _christmasApplied;
        private UIManager _uiManager;

        public SettingsWindow()
        {
            InitializeComponent();

            WindowPlacementHelper.SetPlacement(new WindowInteropHelper(this).EnsureHandle(), AppDataHelper.SettingsWindowPlacement);

            Loaded += (_, _) =>
            {
                _uiManager = FlyoutHandler.Instance.UIManager;
                _uiManager.PropertyChanged += OnUIManagerPropertyChanged;
                UpdateChristmasTheme();
            };
        }

        private void OnUIManagerPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(UIManager.IsChristmasThemeActive))
            {
                UpdateChristmasTheme();
            }
        }

        /// <summary>
        /// Dresses this window, and only this window, for Christmas. The brushes go straight into the window's own
        /// resources so they beat the app-wide theme, and the window is pinned to the dark theme the palette is made for.
        /// </summary>
        private void UpdateChristmasTheme()
        {
            bool on = _uiManager?.IsChristmasThemeActive ?? false;

            ChristmasLayer.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            ChristmasBackdrop.Visibility = ChristmasLayer.Visibility;

            if (on == _christmasApplied)
                return;

            _christmasApplied = on;

            if (on)
            {
                foreach (DictionaryEntry entry in ChristmasResources.Value)
                {
                    Resources[entry.Key] = entry.Value;
                }

                ThemeManager.SetRequestedTheme(this, ElementTheme.Dark);
                // The window style might not read the page background key, so set it on the window too
                Background = Resources[ChristmasBackgroundKey] as Brush;
            }
            else
            {
                foreach (DictionaryEntry entry in ChristmasResources.Value)
                {
                    Resources.Remove(entry.Key);
                }

                ThemeManager.SetRequestedTheme(this, ElementTheme.Default);
                ClearValue(BackgroundProperty);
            }
        }

        protected override void OnActivated(EventArgs e)
        {
            if (!_isActive)
            {
                Workarounds.RenderLoopFix.ApplyFix();
                _isActive = true;
            }

            // Automatic follows the calendar, so a window left open past a date change catches up when it's used again
            UpdateChristmasTheme();

            base.OnActivated(e);
        }

        protected override void OnDeactivated(EventArgs e)
        {
            _isActive = false;

            base.OnDeactivated(e);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            AppDataHelper.SettingsWindowPlacement = WindowPlacementHelper.GetPlacement(new WindowInteropHelper(this).Handle);
            e.Cancel = true;
            Hide();

            base.OnClosing(e);
        }
    }
}
