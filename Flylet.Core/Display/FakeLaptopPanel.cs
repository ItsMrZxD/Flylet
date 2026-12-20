#if FAKE_LAPTOP
using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Flylet.Core.Display
{
    /// <summary>
    /// Test-only stand-in for a laptop's built-in screen, so the brightness flyout can be tried on a desktop PC.
    /// Compiled only into builds made with /p:FakeLaptop=true (tools/dev-install.ps1 -FakeLaptop); see tools/fake-laptop.md.
    /// </summary>
    /// <remarks>
    /// The PC's main monitor plays the laptop screen and no monitor answers DDC/CI, like a laptop with nothing
    /// plugged in. The fake answers where Flylet would ask WMI (WmiMonitorBrightness, WmiMonitorConnectionParams).
    /// </remarks>
    public static class FakeLaptopPanel
    {
        private static readonly object gate = new();
        private static byte[] levels = Enumerable.Range(0, 101).Select(i => (byte)i).ToArray();
        private static double brightness = 50;
        private static long readyAtTick;
        private static string logFile;

        public static bool IsOn { get; private set; }

        /// <summary>
        /// Whether Windows reports the screen as built in (VideoOutputTechnology = internal). Some laptops don't,
        /// which is one way the slider went missing in issue #5.
        /// </summary>
        public static bool ReportedAsInternal { get; private set; } = true;

        /// <summary>
        /// Turns the fake on if <paramref name="settingsFile"/> exists. Lines of key=value: levels (comma list of the
        /// percentages the screen accepts), brightness, wmiDelaySeconds (how long after start WMI has no answer, like
        /// Windows' brightness service not being ready at login), internal (true/false).
        /// </summary>
        public static void Load(string settingsFile)
        {
            if (!File.Exists(settingsFile))
                return;

            logFile = Path.ChangeExtension(settingsFile, ".log");
            int delaySeconds = 0;

            foreach (string raw in File.ReadAllLines(settingsFile))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith('#') || eq < 0)
                    continue;

                string key = line[..eq].Trim().ToLowerInvariant();
                string value = line[(eq + 1)..].Trim();

                switch (key)
                {
                    case "levels":
                        levels = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Select(byte.Parse).ToArray();
                        break;
                    case "brightness":
                        brightness = double.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "wmidelayseconds":
                        delaySeconds = int.Parse(value, CultureInfo.InvariantCulture);
                        break;
                    case "internal":
                        ReportedAsInternal = bool.Parse(value);
                        break;
                }
            }

            readyAtTick = Environment.TickCount64 + delaySeconds * 1000L;
            IsOn = true;

            string range = levels.Length > 0 ? $"{levels.Min()}-{levels.Max()}" : "none";
            Log($"on: {levels.Length} levels ({range}), brightness {brightness}, WMI after {delaySeconds} s, internal {ReportedAsInternal}");
        }

        /// <summary>What WmiMonitorBrightness.Level returns: nothing until the brightness service is "ready".</summary>
        internal static byte[] Levels
        {
            get
            {
                bool ready = Environment.TickCount64 >= readyAtTick;
                Log($"levels asked: {(ready ? "ready" : "not ready yet")}");
                return ready ? levels : Array.Empty<byte>();
            }
        }

        internal static double Brightness
        {
            get { lock (gate) return brightness; }
            set
            {
                lock (gate) brightness = value;
                Log($"brightness set to {value}");
            }
        }

        internal static void Log(string message)
        {
            try
            {
                lock (gate)
                    File.AppendAllText(logFile, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
#endif
