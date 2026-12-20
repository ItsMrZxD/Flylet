using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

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
            Color.FromRgb(0xE0, 0x41, 0x4A), // red
            Color.FromRgb(0xF5, 0xC4, 0x51), // gold
            Color.FromRgb(0x3D, 0xB8, 0x74), // green
            Color.FromRgb(0x5B, 0xA8, 0xF0), // blue
        };

        private static readonly Brush[] FlakeBrushes = CreateFlakeBrushes();
        private static readonly Brush[] BulbBrushes = CreateBulbBrushes();
        private static readonly Brush[] GlowBrushes = CreateGlowBrushes();
        private static readonly Pen WirePen = CreateWirePen();

        private struct Flake
        {
            public double X, Y, Radius, Speed, Sway, SwayRate, Phase;
            public int Tier;
        }

        private readonly Flake[] flakes = new Flake[FlakeCount];
        private readonly Random random = new();
        private readonly Stopwatch clock = new();
        private double lastTick;
        private double lastWidth;
        private bool ticking;

        public ChristmasOverlay()
        {
            IsHitTestVisible = false;
            Focusable = false;
            SnapsToDevicePixels = true;

            Loaded += (_, _) => UpdateTicking();
            Unloaded += (_, _) => StopTicking();
            IsVisibleChanged += (_, _) => UpdateTicking();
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
            InvalidateVisual();

            if (ticking || !MotionAllowed)
                return;

            ticking = true;
            lastTick = clock.Elapsed.TotalSeconds;
            clock.Start();
            CompositionTarget.Rendering += OnRendering;
        }

        private void StopTicking()
        {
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
            InvalidateVisual();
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

                    flakes[i] = new Flake
                    {
                        X = random.NextDouble() * width,
                        Y = random.NextDouble() * height,
                        // Bigger flakes are nearer: larger, faster, brighter
                        Radius = 1.0 + depth * 1.8,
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
                dc.DrawEllipse(FlakeBrushes[flake.Tier], null, new Point(x, flake.Y), flake.Radius, flake.Radius);
            }

            DrawLights(dc, width, time);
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

                    int color = bulb % BulbBrushes.Length;
                    // Each bulb breathes on its own rhythm, so the string looks alive rather than blinking in step
                    double glow = 0.55 + 0.45 * Math.Sin(time * 2.2 + bulb * 1.7);

                    dc.PushOpacity(glow);
                    dc.DrawEllipse(GlowBrushes[color], null, new Point(x, y + 4), 9, 9);
                    dc.Pop();
                    dc.DrawEllipse(BulbBrushes[color], null, new Point(x, y + 4), 3.2, 4.2);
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
                var brush = new SolidColorBrush(Color.FromArgb((byte)(opacities[i] * 255), 0xF6, 0xFA, 0xFF));
                brush.Freeze();
                brushes[i] = brush;
            }
            return brushes;
        }

        private static Brush[] CreateBulbBrushes()
        {
            var brushes = new Brush[BulbColors.Length];
            for (int i = 0; i < brushes.Length; i++)
            {
                var brush = new SolidColorBrush(BulbColors[i]);
                brush.Freeze();
                brushes[i] = brush;
            }
            return brushes;
        }

        private static Brush[] CreateGlowBrushes()
        {
            var brushes = new Brush[BulbColors.Length];
            for (int i = 0; i < brushes.Length; i++)
            {
                var c = BulbColors[i];
                var brush = new RadialGradientBrush(
                    Color.FromArgb(0x90, c.R, c.G, c.B),
                    Color.FromArgb(0x00, c.R, c.G, c.B));
                brush.Freeze();
                brushes[i] = brush;
            }
            return brushes;
        }

        private static Pen CreateWirePen()
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(0xC0, 0x3A, 0x5C, 0x50)), 1.5);
            pen.Freeze();
            return pen;
        }
    }
}
