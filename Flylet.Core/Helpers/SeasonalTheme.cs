using System;

namespace Flylet.Core.Helpers
{
    /// <summary>
    /// Whether the settings window wears its Christmas look: always, never, or only around the holidays.
    /// </summary>
    public enum SeasonalThemeMode
    {
        Auto,
        On,
        Off,
    }

    public static class SeasonalTheme
    {
        /// <summary>December 1 to January 6 (Epiphany), so the look outlasts the 25th by a couple of weeks.</summary>
        public static bool IsChristmasSeason(DateTime date) =>
            date.Month == 12 || (date.Month == 1 && date.Day <= 6);

        public static bool IsChristmasThemeActive(SeasonalThemeMode mode, DateTime today) => mode switch
        {
            SeasonalThemeMode.On => true,
            SeasonalThemeMode.Off => false,
            _ => IsChristmasSeason(today),
        };
    }
}
