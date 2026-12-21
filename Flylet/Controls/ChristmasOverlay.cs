using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Flylet.Controls
{
    /// <summary>
    /// Falling snow and a string of twinkling lights along the top edge. Draws over the settings window and lets
    /// every click through; it only ticks while it is on screen.
    /// </summary>
    public sealed class ChristmasOverlay : FrameworkElement
    {
        private const int FlakeCount = 70;
        private const double SwagWidth = 130;
        private const double SwagSag = 18;
        private const double FrameInterval = 1.0 / 30;

        // Keeps the string off the app name on the left and the three caption buttons on the right
        private const double LightsLeftInset = 130;
        private const double LightsRightInset = 150;

        // Declared first: the brush arrays below are built from it, and statics initialize in textual order
        private static readonly Color[] BulbColors =
        {
            Color.FromRgb(0xE8, 0x34, 0x3A), // red
            Color.FromRgb(0xF5, 0xA0, 0x2A), // amber
            Color.FromRgb(0xF5, 0xD5, 0x4A), // yellow
            Color.FromRgb(0x52, 0xC9, 0x5A), // green
            Color.FromRgb(0x3D, 0x8B, 0xF2), // blue
        };

        // The colours along the string, in an uneven order like a real string of lights
        private static readonly int[] BulbOrder = { 2, 0, 3, 4, 0, 4, 3, 0, 4, 0, 1, 0, 3, 4, 0, 3, 1, 4 };

        private static readonly Brush[] FlakeBrushes = CreateFlakeBrushes();
        private static readonly Brush[] BulbBrushes = CreateBulbBrushes();
        // Each bulb's glow at every brightness step: drawing it with PushOpacity instead would render each bulb
        // through its own temporary layer on every frame, and the graphics driver keeps the memory those take
        private const int GlowLevels = 64;
        private static readonly Brush[][] GlowBrushes = CreateGlowBrushes();
        private static readonly Pen WirePen = CreateWirePen();

        private struct Flake
        {
            public double X, Y, Radius, Speed, Sway, SwayRate, Phase;
            public int Tier, Pattern;
        }

        // Pixel-art snowflakes, one string per row, '#' a lit pixel. Small ones for far flakes, big ones for near
        private static readonly string[][] Patterns =
        {
            new[] { "#" },
            new[] { ".#.", "###", ".#." },
            new[] { "#...#", ".#.#.", "..#..", ".#.#.", "#...#" },
            new[] { "..#..", ".#.#.", "#...#", ".#.#.", "..#.." },
            new[] { "...#...", ".#.#.#.", "..###..", "#######", "..###..", ".#.#.#.", "...#..." },
            new[] { "#..#..#", ".#.#.#.", "..###..", "###.###", "..###..", ".#.#.#.", "#..#..#" },
            new[] { "...#...", ".#####.", ".#...#.", "##.#.##", ".#...#.", ".#####.", "...#..." },
        };

        // Which patterns each depth tier picks from, far to near
        private static readonly int[][] PatternsByTier =
        {
            new[] { 0, 1 },
            new[] { 1, 2, 3 },
            new[] { 3, 4, 6 },
            new[] { 4, 5, 6 },
        };

        private const double PixelSize = 2;

        private static readonly ImageSource[][] FlakeImages = CreateFlakeImages();

        private static ImageSource[][] CreateFlakeImages()
        {
            var images = new ImageSource[Patterns.Length][];
            for (int p = 0; p < Patterns.Length; p++)
            {
                var rows = Patterns[p];
                var geometry = new GeometryGroup();
                for (int y = 0; y < rows.Length; y++)
                {
                    for (int x = 0; x < rows[y].Length; x++)
                    {
                        if (rows[y][x] == '#')
                        {
                            geometry.Children.Add(new RectangleGeometry(new Rect(x, y, 1, 1)));
                        }
                    }
                }
                geometry.Freeze();

                images[p] = new ImageSource[FlakeBrushes.Length];
                for (int tier = 0; tier < FlakeBrushes.Length; tier++)
                {
                    var image = new DrawingImage(new GeometryDrawing(FlakeBrushes[tier], null, geometry));
                    image.Freeze();
                    images[p][tier] = image;
                }
            }
            return images;
        }

        private readonly Flake[] flakes = new Flake[FlakeCount];
        private readonly Random random = new();
        private readonly Stopwatch clock = new();
        private double lastTick;
        private double lastWidth;
        private bool ticking;

        // Everything is drawn into this and the element only shows it, so a frame updates it without a layout pass,
        // and emptying it as the window hides lets go of every brush, picture and shape the last frame used
        private readonly DrawingGroup scene = new();

        /// <summary>
        /// Hangs a stocking (design 1-10) on a settings element while the Christmas theme is on: on the last letter of
        /// a section title or switch name, or from the bottom corner of a button. Set in the tabs' XAML.
        /// </summary>
        public static readonly DependencyProperty StockingProperty = DependencyProperty.RegisterAttached(
            "Stocking", typeof(int), typeof(ChristmasOverlay), new PropertyMetadata(0, OnStockingChanged));

        public static int GetStocking(DependencyObject element) => (int)element.GetValue(StockingProperty);

        public static void SetStocking(DependencyObject element, int value) => element.SetValue(StockingProperty, value);

        private static readonly List<WeakReference<FrameworkElement>> StockingHosts = new();

        private static void OnStockingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FrameworkElement element && (int)e.OldValue == 0 && (int)e.NewValue != 0)
            {
                StockingHosts.Add(new WeakReference<FrameworkElement>(element));
            }
        }

        private const double StockingHeight = 28;
        // The hanging loop's spot in the pictures, as a share of their width and height
        private const double LoopX = 0.91, LoopY = 0.03;

        private static readonly Lazy<ImageSource[]> StockingImages = new(() =>
        {
            var images = new ImageSource[10];
            for (int i = 0; i < images.Length; i++)
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri($"pack://application:,,,/Assets/Images/OverpricedStuff/overpriced-stuff-{i + 1}.png");
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
                images[i] = image;
            }
            return images;
        });

        private void DrawStockings(DrawingContext dc, double time)
        {
            StockingHosts.RemoveAll(r => !r.TryGetTarget(out _));

            for (int i = 0; i < StockingHosts.Count; i++)
            {
                if (!StockingHosts[i].TryGetTarget(out var host) || !host.IsVisible || !TryGetHangPoint(host, out var point))
                    continue;

                int design = Math.Clamp(GetStocking(host), 1, 10);
                var image = StockingImages.Value[design - 1];
                double h = StockingHeight;
                double w = h * image.Width / image.Height;

                // A slow, small swing, each on its own beat
                double angle = MotionAllowed ? 5 * Math.Sin(time * 1.3 + i * 1.9) : 0;

                dc.PushTransform(new TranslateTransform(point.X, point.Y));
                dc.PushTransform(new RotateTransform(angle));
                dc.DrawImage(image, new Rect(-w * LoopX, -h * LoopY, w, h));
                dc.Pop();
                dc.Pop();
            }
        }

        /// <summary>
        /// Where the stocking's loop hooks on, in this overlay's coordinates: the top of the last letter of the
        /// element's first text (its title or name), or a button's bottom-right corner. False while that spot is
        /// scrolled out of its page.
        /// </summary>
        private bool TryGetHangPoint(FrameworkElement host, out Point point)
        {
            point = default;
            try
            {
                FrameworkElement anchor;
                Point local;
                if (host is System.Windows.Controls.Primitives.ButtonBase)
                {
                    anchor = host;
                    local = new Point(host.ActualWidth - 10, host.ActualHeight - 3);
                }
                else
                {
                    anchor = host as TextBlock ?? FindFirstText(host);
                    if (anchor == null)
                        return false;
                    double textWidth = Math.Min(anchor.DesiredSize.Width, anchor.ActualWidth);
                    local = new Point(textWidth - 4, 4);
                }

                if (PresentationSource.FromVisual(anchor) == null)
                    return false;

                point = anchor.TransformToVisual(this).Transform(local);

                // Only while the spot is inside the visible part of its scrolling page
                var scroller = FindAncestor<ScrollViewer>(anchor);
                if (scroller != null)
                {
                    var view = scroller.TransformToVisual(this).TransformBounds(new Rect(0, 0, scroller.ViewportWidth, scroller.ViewportHeight));
                    if (!view.Contains(point))
                        return false;
                }
                return true;
            }
            catch (InvalidOperationException)
            {
                // Not in this window's tree (yet)
                return false;
            }
        }

        private static TextBlock FindFirstText(DependencyObject root)
        {
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                if (child is TextBlock text && text.IsVisible && text.ActualWidth > 0)
                    return text;
                var found = FindFirstText(child);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static T FindAncestor<T>(DependencyObject child) where T : DependencyObject
        {
            for (var parent = VisualTreeHelper.GetParent(child); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (parent is T match)
                    return match;
            }
            return null;
        }

        public ChristmasOverlay()
        {
            IsHitTestVisible = false;
            Focusable = false;
            SnapsToDevicePixels = true;

            Loaded += (_, _) => UpdateTicking();
            Unloaded += (_, _) => StopTicking();
            IsVisibleChanged += (_, _) => UpdateTicking();
            LayoutUpdated += OnLayoutUpdated;
        }

        /// <summary>
        /// Without motion nothing ticks, so the stockings would stay where they were first drawn while the user
        /// switches tabs or scrolls. Both change the layout, so the scene is drawn again after every layout pass.
        /// </summary>
        private void OnLayoutUpdated(object sender, EventArgs e)
        {
            if (!ticking && IsLoaded && IsVisible)
            {
                Redraw();
            }
        }

        // Windows' "animation effects" switch off means no motion: the snow and lights are drawn once and stay put
        private static bool MotionAllowed => SystemParameters.ClientAreaAnimation;

        private void UpdateTicking()
        {
            if (IsLoaded && IsVisible)
            {
                StartTicking();
            }
            else
            {
                StopTicking();
            }
        }

        private void StartTicking()
        {
            Redraw();

            if (ticking || !MotionAllowed)
                return;

            ticking = true;
            lastTick = clock.Elapsed.TotalSeconds;
            clock.Start();
            CompositionTarget.Rendering += OnRendering;
        }

        private void StopTicking()
        {
            // Hidden (the settings window only hides when closed): an empty scene keeps nothing alive.
            // Also without motion, where nothing ticks but the scene was drawn once
            using (scene.Open()) { }

            if (!ticking)
                return;

            ticking = false;
            CompositionTarget.Rendering -= OnRendering;
            clock.Stop();
        }

        private void OnRendering(object sender, EventArgs e)
        {
            // A minimized window isn't drawn, so there's nothing to animate
            if (Window.GetWindow(this)?.WindowState == WindowState.Minimized)
            {
                lastTick = clock.Elapsed.TotalSeconds;
                return;
            }

            double now = clock.Elapsed.TotalSeconds;
            double dt = now - lastTick;
            if (dt < FrameInterval)
                return;

            lastTick = now;
            Advance(Math.Min(dt, 0.25));
            Redraw();
        }

        private void Advance(double dt)
        {
            double width = ActualWidth;
            double height = ActualHeight;

            for (int i = 0; i < flakes.Length; i++)
            {
                ref var flake = ref flakes[i];
                flake.Y += flake.Speed * dt;

                if (flake.Y - flake.Radius > height)
                {
                    flake.Y = -flake.Radius;
                    flake.X = random.NextDouble() * width;
                }
            }
        }

        private void PlaceFlakes(double width, double height)
        {
            // Rescale rather than reseed on a resize, so the snow doesn't jump
            if (lastWidth > 0)
            {
                double scale = width / lastWidth;
                for (int i = 0; i < flakes.Length; i++)
                {
                    flakes[i].X *= scale;
                }
            }
            else
            {
                for (int i = 0; i < flakes.Length; i++)
                {
                    int tier = random.Next(FlakeBrushes.Length);
                    double depth = tier / (double)(FlakeBrushes.Length - 1);
                    var choices = PatternsByTier[tier];
                    int pattern = choices[random.Next(choices.Length)];

                    flakes[i] = new Flake
                    {
                        X = random.NextDouble() * width,
                        Y = random.NextDouble() * height,
                        // Bigger flakes are nearer: larger, faster, brighter
                        Radius = Patterns[pattern].Length * PixelSize / 2,
                        Pattern = pattern,
                        Speed = 14 + depth * 34 + random.NextDouble() * 10,
                        Sway = 4 + random.NextDouble() * 10,
                        SwayRate = 0.4 + random.NextDouble() * 0.8,
                        Phase = random.NextDouble() * Math.PI * 2,
                        Tier = tier,
                    };
                }
            }

            lastWidth = width;
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawDrawing(scene);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            if (IsVisible)
            {
                Redraw();
            }
        }

        private void Redraw()
        {
            using var dc = scene.Open();
            DrawScene(dc);
        }

        private void DrawScene(DrawingContext dc)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < 1 || height < 1)
                return;

            if (width != lastWidth)
            {
                PlaceFlakes(width, height);
            }

            double time = clock.Elapsed.TotalSeconds;

            foreach (var flake in flakes)
            {
                double x = flake.X + Math.Sin(time * flake.SwayRate + flake.Phase) * flake.Sway;
                double size = flake.Radius * 2;
                // Whole pixels keep the pixel art crisp
                var rect = new Rect(Math.Round(x - flake.Radius), Math.Round(flake.Y - flake.Radius), size, size);
                dc.DrawImage(FlakeImages[flake.Pattern][flake.Tier], rect);
            }

            dc.DrawRectangle(CandyCaneBrush, null, new Rect(0, 0, width, CandyCaneHeight));
            DrawLights(dc, width, time);

            // A picture that won't load must cost the stockings, not the app (an error in OnRender ends Flylet)
            try
            {
                DrawStockings(dc, time);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"{nameof(ChristmasOverlay)}: {ex.Message}");
            }
        }

        private const double CandyCaneHeight = 5;

        // Red and white diagonal stripes: hard stops repeated every 8 px along the diagonal
        private static readonly Brush CandyCaneBrush = CreateCandyCaneBrush();

        private static Brush CreateCandyCaneBrush()
        {
            var red = Color.FromRgb(0xD3, 0x2F, 0x2F);
            var white = Color.FromRgb(0xF6, 0xFA, 0xFF);
            var brush = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, 0),
                EndPoint = new Point(8, -8),
                SpreadMethod = GradientSpreadMethod.Repeat,
                GradientStops =
                {
                    new GradientStop(red, 0), new GradientStop(red, 0.5),
                    new GradientStop(white, 0.5), new GradientStop(white, 1),
                },
            };
            brush.Freeze();
            return brush;
        }

        private static void DrawLights(DrawingContext dc, double width, double time)
        {
            double start = LightsLeftInset;
            double span = width - LightsLeftInset - LightsRightInset;
            if (span < SwagWidth)
                return;

            int swags = Math.Max(1, (int)Math.Round(span / SwagWidth));
            double step = span / swags;

            var wire = new StreamGeometry();
            using (var ctx = wire.Open())
            {
                ctx.BeginFigure(new Point(start, -2), false, false);
                for (int s = 0; s < swags; s++)
                {
                    double x0 = start + s * step;
                    ctx.QuadraticBezierTo(new Point(x0 + step / 2, SwagSag * 1.6), new Point(x0 + step, -2), true, false);
                }
            }
            wire.Freeze();
            dc.DrawGeometry(null, WirePen, wire);

            int bulb = 0;
            for (int s = 0; s < swags; s++)
            {
                double x0 = start + s * step;
                for (int k = 1; k <= 3; k++)
                {
                    double t = k / 4.0;
                    // Point on the swag's quadratic curve, with the end points at y = -2 and the control point at 1.6 * sag
                    double x = x0 + step * t;
                    double y = -2 + 2 * t * (1 - t) * (SwagSag * 1.6 + 2);

                    int color = BulbOrder[bulb % BulbOrder.Length];
                    // Each bulb breathes on its own rhythm, so the string looks alive rather than blinking in step
                    double glow = 0.55 + 0.45 * Math.Sin(time * 2.2 + bulb * 1.7);

                    // Hangs from the wire, leaning a little with its slope and a little on its own
                    double slope = 2 * (1 - 2 * t) * (SwagSag * 1.6 + 2) / step;
                    double angle = Math.Atan(slope) * 180 / Math.PI * 0.5 + (bulb % 3 - 1) * 6;

                    dc.PushTransform(new TranslateTransform(x, y));
                    dc.PushTransform(new RotateTransform(angle));
                    var glowBrush = GlowBrushes[color][(int)Math.Round(glow * (GlowLevels - 1))];
                    dc.DrawEllipse(glowBrush, null, new Point(0, 8.5), 12, 12);
                    dc.DrawRectangle(SocketBrush, null, new Rect(-2.1, -0.5, 4.2, 4));
                    dc.DrawGeometry(BulbBrushes[color], null, BulbShape);
                    dc.DrawEllipse(HighlightBrush, null, new Point(-1.3, 7.2), 0.8, 1.9);
                    dc.Pop();
                    dc.Pop();
                    bulb++;
                }
            }
        }

        private static Brush[] CreateFlakeBrushes()
        {
            // Dim and small up to bright and large; kept low so the snow never fights the text under it
            double[] opacities = { 0.28, 0.38, 0.5, 0.62 };
            var brushes = new Brush[opacities.Length];
            for (int i = 0; i < brushes.Length; i++)
            {
                var brush = new SolidColorBrush(Color.FromArgb((byte)(opacities[i] * 255), 0xD8, 0xF4, 0xF8));
                brush.Freeze();
                brushes[i] = brush;
            }
            return brushes;
        }

        // A C9-style bulb hanging from its socket at (0, 0): widest near the top, rounding to a soft point at the bottom
        private static readonly Geometry BulbShape = CreateBulbShape();
        private static readonly Brush SocketBrush = CreateFrozen(new SolidColorBrush(Color.FromRgb(0x16, 0x24, 0x1C)));
        private static readonly Brush HighlightBrush = CreateFrozen(new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)));

        private static Brush CreateFrozen(Brush brush)
        {
            brush.Freeze();
            return brush;
        }

        private static Geometry CreateBulbShape()
        {
            var geometry = Geometry.Parse("M -2.2,3.2 C -4.1,5.2 -4.4,9.2 -2.5,12 Q 0,15.4 2.5,12 C 4.4,9.2 4.1,5.2 2.2,3.2 Z");
            geometry.Freeze();
            return geometry;
        }

        private static Brush[] CreateBulbBrushes()
        {
            // Lit glass: pale near the filament, the full colour around it, a little darker at the edges
            var brushes = new Brush[BulbColors.Length];
            for (int i = 0; i < brushes.Length; i++)
            {
                var c = BulbColors[i];
                var brush = new RadialGradientBrush
                {
                    GradientOrigin = new Point(0.45, 0.45),
                    Center = new Point(0.5, 0.5),
                    RadiusX = 0.6,
                    RadiusY = 0.6,
                    GradientStops =
                    {
                        new GradientStop(Mix(c, Colors.White, 0.55), 0),
                        new GradientStop(c, 0.5),
                        new GradientStop(Mix(c, Colors.Black, 0.3), 1),
                    },
                };
                brush.Freeze();
                brushes[i] = brush;
            }
            return brushes;
        }

        private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

        private static Brush[][] CreateGlowBrushes()
        {
            // The glow's opacity multiplied into its colours: the same picture as PushOpacity on the one ellipse
            var brushes = new Brush[BulbColors.Length][];
            for (int i = 0; i < brushes.Length; i++)
            {
                var c = BulbColors[i];
                brushes[i] = new Brush[GlowLevels];
                for (int level = 0; level < GlowLevels; level++)
                {
                    double opacity = level / (double)(GlowLevels - 1);
                    var brush = new RadialGradientBrush(
                        Color.FromArgb((byte)Math.Round(0x90 * opacity), c.R, c.G, c.B),
                        Color.FromArgb(0x00, c.R, c.G, c.B));
                    brush.Freeze();
                    brushes[i][level] = brush;
                }
            }
            return brushes;
        }

        private static Pen CreateWirePen()
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(0xE6, 0x0E, 0x16, 0x12)), 1.6);
            pen.Freeze();
            return pen;
        }
    }
}
