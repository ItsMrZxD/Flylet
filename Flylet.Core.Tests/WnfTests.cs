using Flylet.Core.Interop;
using Xunit;

namespace Flylet.Core.Tests
{
    public class WnfTests
    {
        [Fact]
        public void QueryOfAnUnknownStateReturnsEmptyData()
        {
            // Not a real state name: the query fails, which must give empty data, not garbage or a crash
            var data = Wnf.QueryWnf(0x1234);

            Assert.NotNull(data);
            Assert.Equal(0u, data.Changestamp);
        }

        [Fact]
        public void QueryOfLogonCompleteDoesNotThrow()
        {
            // The state NpsmService subscribes to. Its value depends on the PC, so only check the call is safe.
            var data = Wnf.QueryWnf(0xD83063EA3BE3835);

            Assert.NotNull(data);
            Assert.True(data.Data == null || data.Data.Length <= 4096);
        }
    }
}
