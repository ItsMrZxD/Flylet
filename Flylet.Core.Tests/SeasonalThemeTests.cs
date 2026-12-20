using System;
using Flylet.Core.Helpers;
using Xunit;

namespace Flylet.Core.Tests
{
    public class SeasonalThemeTests
    {
        [Theory]
        [InlineData(2026, 11, 30, false)]
        [InlineData(2026, 12, 1, true)]
        [InlineData(2026, 12, 25, true)]
        [InlineData(2026, 12, 31, true)]
        [InlineData(2027, 1, 1, true)]
        [InlineData(2027, 1, 6, true)]
        [InlineData(2027, 1, 7, false)]
        [InlineData(2027, 7, 4, false)]
        public void AutoFollowsTheSeason(int year, int month, int day, bool expected)
        {
            Assert.Equal(expected, SeasonalTheme.IsChristmasThemeActive(SeasonalThemeMode.Auto, new DateTime(year, month, day)));
        }

        [Fact]
        public void OnAndOffIgnoreTheDate()
        {
            var summer = new DateTime(2027, 7, 4);
            var winter = new DateTime(2026, 12, 25);

            Assert.True(SeasonalTheme.IsChristmasThemeActive(SeasonalThemeMode.On, summer));
            Assert.False(SeasonalTheme.IsChristmasThemeActive(SeasonalThemeMode.Off, winter));
        }
    }
}
