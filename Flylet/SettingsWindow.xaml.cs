using Flylet.Helpers;
using Flylet.UI;
using ModernWpf;
using System;
using System.Collections;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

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
                // The app switching between light and dark decides whether this window must pin dark itself
                ThemeManager.Current.ActualApplicationThemeChanged += (_, _) => UpdateChristmasRequestedTheme();
                UpdateChristmasTheme();
            };

            // Closing only hides this window, so the hills picture is let go here or it would stay for the app's life
            IsVisibleChanged += (_, _) => UpdateChristmasTheme();

            // A wider window or a sharper screen needs a bigger copy of the hills
            SizeChanged += (_, e) =>
            {
                if (e.WidthChanged && ChristmasBackdrop.Source != null)
                    UpdateBackdrop(true);
            };
            DpiChanged += (_, _) =>
            {
                if (ChristmasBackdrop.Source != null)
                    UpdateBackdrop(true);
            };
        }

        private const string BackdropUri = "pack://application:,,,/Assets/Images/OverpricedStuff/overpriced-stuff-11.png";

        // overpriced-stuff-11.png's own width: never decoded wider than this
        private const int BackdropFullWidth = 2000;

        // The picture fades in from clear at its top edge to solid this far down (its sky meets the window's)
        private const double BackdropFadeEnd = 0.35;

        private int _backdropPixelWidth;

        private void UpdateBackdrop(bool show)
        {
            if (!show)
            {
                if (ChristmasBackdrop.Source == null)
                    return;

                ChristmasBackdrop.Source = null;
                _backdropPixelWidth = 0;

                // The picture's pixels live outside .NET and are only given back when its wrapper is finalized,
                // which could be long after in an idle tray app. Once the window is gone, one full collection
                // returns them (UIManager does the same after decoding a GIF)
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                {
                    if (ChristmasBackdrop.Source != null)
                        return;

                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                });
                return;
            }

            int width = GetBackdropPixelWidth();
            if (ChristmasBackdrop.Source != null && width <= _backdropPixelWidth)
                return;

            try
            {
                ChristmasBackdrop.Source = LoadBackdrop(width);
                _backdropPixelWidth = width;
            }
            catch (Exception ex)
            {
                // The window must open without its hills rather than not at all
                System.Diagnostics.Debug.WriteLine($"{nameof(SettingsWindow)}: {ex.Message}");
            }
        }

        /// <summary>
        /// The picture spans the window's width, so it's decoded at that many screen pixels, not its full 2000:
        /// about a quarter of the memory in a 1000 px window. Rounded up in steps, so dragging the window wider
        /// decodes again only now and then.
        /// </summary>
        private int GetBackdropPixelWidth()
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int pixels = (int)Math.Ceiling(Math.Max(ActualWidth, 1) * scale / 256) * 256;
            return Math.Clamp(pixels, 256, BackdropFullWidth);
        }

        /// <summary>
        /// Decodes the hills at the given width and bakes the top fade into their alpha. An OpacityMask did the fade
        /// before, but that draws the picture through an extra layer on every frame of the falling snow.
        /// </summary>
        private static BitmapSource LoadBackdrop(int pixelWidth)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(BackdropUri);
            image.DecodePixelWidth = pixelWidth;
            image.CacheOption = BitmapCacheOption.OnLoad;
            // Not into WPF's picture cache, where a copy could outlive the window
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.EndInit();

            var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int width = bgra.PixelWidth, height = bgra.PixelHeight, stride = width * 4;
            var pixels = new byte[stride * height];
            bgra.CopyPixels(pixels, stride, 0);

            int fadeRows = Math.Min(height, (int)Math.Ceiling(height * BackdropFadeEnd));
            for (int y = 0; y < fadeRows; y++)
            {
                double k = Math.Min(1, (y + 0.5) / height / BackdropFadeEnd);
                for (int i = y * stride + 3; i < (y + 1) * stride; i += 4)
                {
                    pixels[i] = (byte)(pixels[i] * k + 0.5);
                }
            }

            // Stretch="Uniform" sizes it to the window, so its DPI doesn't matter
            var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            result.Freeze();
            return result;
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
            UpdateBackdrop(on && IsVisible);

            if (on == _christmasApplied)
                return;

            _christmasApplied = on;

            if (on)
            {
                foreach (DictionaryEntry entry in ChristmasResources.Value)
                {
                    Resources[entry.Key] = entry.Value;
                }

                UpdateChristmasRequestedTheme();
                // The window style might not read the page background key, so set it on the window too
                Background = Resources[ChristmasBackgroundKey] as Brush;
            }
            else
            {
                foreach (DictionaryEntry entry in ChristmasResources.Value)
                {
                    Resources.Remove(entry.Key);
                }

                UpdateChristmasRequestedTheme();
                ClearValue(BackgroundProperty);
            }
        }

        /// <summary>
        /// The palette is made for the dark theme. Pinning a window's theme makes ModernWpf build that window its own
        /// set of theme resources (about 5 MB that stays after the window closes), so the window is pinned to dark
        /// only while the app isn't dark already.
        /// </summary>
        private void UpdateChristmasRequestedTheme()
        {
            if (_christmasApplied && ThemeManager.Current.ActualApplicationTheme != ApplicationTheme.Dark)
            {
                ThemeManager.SetRequestedTheme(this, ElementTheme.Dark);
            }
            else
            {
                ClearValue(ThemeManager.RequestedThemeProperty);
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
