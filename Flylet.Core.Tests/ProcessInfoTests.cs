using Flylet.Core.Interop;
using System;
using Xunit;

namespace Flylet.Core.Tests
{
    public class ProcessInfoTests
    {
        [Fact]
        public void AppUserModelIdOfAnUnpackagedProcessIsEmpty()
        {
            // The test runner isn't packaged; this must return "" rather than throw
            Assert.Equal(string.Empty, NativeMethods.GetProcessAppUserModelId((uint)Environment.ProcessId));
        }

        [Fact]
        public void AppUserModelIdOfAGoneProcessIsEmpty()
        {
            // The media app closed before its info was read
            Assert.Equal(string.Empty, NativeMethods.GetProcessAppUserModelId(0xFFFFFFF0));
        }
    }
}
