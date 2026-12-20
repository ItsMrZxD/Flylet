using System;

namespace Flylet.Core.Display
{
    /// <summary>
    /// Reads the range out of WmiMonitorBrightness.Level, the list of brightness percentages a built-in display accepts.
    /// </summary>
    public static class BrightnessLevels
    {
        /// <summary>
        /// The lowest and highest accepted percentage. The list holds the levels themselves (0, 10, 20 ... 100), so its
        /// length says how many steps there are, not how high they go; only a list of every percent has both equal.
        /// </summary>
        public static (double Minimum, double Maximum) GetRange(byte[] levels)
        {
            if (levels == null || levels.Length == 0)
                return (0, 100);

            byte min = byte.MaxValue, max = byte.MinValue;
            foreach (byte level in levels)
            {
                min = Math.Min(min, level);
                max = Math.Max(max, level);
            }

            // A single level can't be a slider; fall back to the full range rather than a zero-width track
            return max > min ? (min, max) : (0, 100);
        }
    }
}
