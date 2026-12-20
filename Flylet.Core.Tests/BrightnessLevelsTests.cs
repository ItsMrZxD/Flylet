using System.Linq;
using Flylet.Core.Display;
using Xunit;

namespace Flylet.Core.Tests
{
    public class BrightnessLevelsTests
    {
        [Fact]
        public void EveryPercentGivesZeroToHundred()
        {
            var levels = Enumerable.Range(0, 101).Select(i => (byte)i).ToArray();

            Assert.Equal((0.0, 100.0), BrightnessLevels.GetRange(levels));
        }

        [Fact]
        public void CoarseLevelsUseTheTopLevelNotTheCount()
        {
            // 0, 10 ... 100 is 11 entries; the old length - 1 gave a 0-10 slider for a 0-100 scale
            var levels = Enumerable.Range(0, 11).Select(i => (byte)(i * 10)).ToArray();

            Assert.Equal((0.0, 100.0), BrightnessLevels.GetRange(levels));
        }

        [Fact]
        public void LowestLevelAboveZeroIsTheMinimum()
        {
            Assert.Equal((5.0, 100.0), BrightnessLevels.GetRange(new byte[] { 5, 50, 100 }));
        }

        [Theory]
        [InlineData(new byte[0])]
        [InlineData(new byte[] { 40 })]
        public void UnusableListFallsBackToFullRange(byte[] levels)
        {
            Assert.Equal((0.0, 100.0), BrightnessLevels.GetRange(levels));
        }

        [Fact]
        public void NullFallsBackToFullRange()
        {
            Assert.Equal((0.0, 100.0), BrightnessLevels.GetRange(null));
        }
    }
}
