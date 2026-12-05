using Flylet.Core.Helpers;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Flylet.Core.Tests
{
    public class CrashLogTests
    {
        private static readonly DateTimeOffset Time = new(2026, 12, 5, 10, 30, 0, TimeSpan.Zero);

        [Fact]
        public void FormatHasVersionOsAndFullException()
        {
            Exception ex;
            try { throw new InvalidOperationException("outer", new ArgumentException("inner")); }
            catch (Exception e) { ex = e; }

            string text = CrashLog.Format("Dispatcher", ex, true, Time, "0.13.1.0", "Windows 10.0.26300", "someone", @"C:\Users\someone");

            Assert.Contains("Version: 0.13.1.0", text);
            Assert.Contains("OS: Windows 10.0.26300", text);
            Assert.Contains("Source: Dispatcher", text);
            Assert.Contains("Fatal: yes", text);
            Assert.Contains("InvalidOperationException: outer", text);
            Assert.Contains("ArgumentException: inner", text);
            Assert.Contains(nameof(FormatHasVersionOsAndFullException), text); // stack trace
        }

        [Fact]
        public void FormatRemovesUserNameAndProfilePath()
        {
            var ex = new FileNotFoundException(@"Could not find C:\Users\Someone\Pictures\bg.gif (someone)");

            string text = CrashLog.Format("AppDomain", ex, true, Time, "1", "os", "someone", @"C:\Users\someone");

            Assert.DoesNotContain("someone", text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(@"%USERPROFILE%\Pictures\bg.gif", text);
            Assert.Contains("(<user>)", text);
        }

        [Fact]
        public void FormatIsCappedInSize()
        {
            var ex = new Exception(new string('x', CrashLog.MaxFileChars * 2));

            string text = CrashLog.Format("AppDomain", ex, true, Time, "1", "os", "", "");

            Assert.True(text.Length <= CrashLog.MaxFileChars + 20);
            Assert.EndsWith("[cut]", text);
        }

        [Fact]
        public void PruneKeepsTheNewestFiles()
        {
            string folder = Path.Combine(Path.GetTempPath(), "flylet-crashlog-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                for (int i = 1; i <= 8; i++)
                    File.WriteAllText(Path.Combine(folder, $"crash-20261205-1000{i:00}-000.txt"), "x");
                File.WriteAllText(Path.Combine(folder, "other.txt"), "x");

                CrashLog.Prune(folder, 5);

                var left = Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(n => n).ToArray();
                Assert.Equal(new[]
                {
                    "crash-20261205-100004-000.txt", "crash-20261205-100005-000.txt", "crash-20261205-100006-000.txt",
                    "crash-20261205-100007-000.txt", "crash-20261205-100008-000.txt", "other.txt"
                }, left);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void WriteLogsTheSameExceptionOnceAndNeverThrows()
        {
            string folder = Path.Combine(Path.GetTempPath(), "flylet-crashlog-test-" + Guid.NewGuid().ToString("N"));
            string oldFolder = CrashLog.Folder;
            CrashLog.Folder = folder;
            try
            {
                var ex = new InvalidOperationException("boom");

                Assert.NotNull(CrashLog.Write("Dispatcher", ex, true));
                Assert.Null(CrashLog.Write("AppDomain", ex, true)); // WPF raises both for one error
                Assert.Null(CrashLog.Write("AppDomain", null, true));
                Assert.True(CrashLog.HasLogs());
                Assert.Single(Directory.GetFiles(folder));
            }
            finally
            {
                CrashLog.Folder = oldFolder;
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }
    }
}
