using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Flylet.Core.Helpers
{
    /// <summary>
    /// A small local crash log: one text file per unhandled exception, kept in the app's own folder.
    /// Partner Center lists every crash as "Uncategorized" with no stack, so this is the only way to see
    /// what actually failed. Nothing is sent anywhere; the user opens the folder and shares a file if they want.
    /// Only the newest <see cref="MaxFiles"/> files are kept, each at most <see cref="MaxFileChars"/> characters.
    /// </summary>
    public static class CrashLog
    {
        public const int MaxFiles = 5;
        public const int MaxFileChars = 32 * 1024;
        public const string FilePrefix = "crash-";

        /// <summary>Non-fatal entries (unobserved task exceptions) written per run, so they can't push real crashes out.</summary>
        public const int MaxNonFatalPerRun = 2;

        private static readonly object _lock = new();
        private static Exception _lastLogged;
        private static int _nonFatalCount;

        /// <summary>The log folder. Set once at startup; null means logging is off.</summary>
        public static string Folder { get; set; }

        /// <summary>App version written into each file.</summary>
        public static string AppVersion { get; set; } = "?";

        public static bool HasLogs()
        {
            try
            {
                return Folder != null && Directory.Exists(Folder) &&
                       Directory.EnumerateFiles(Folder, FilePrefix + "*.txt").Any();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Writes one entry. Never throws: a crash logger that crashes would hide the real error.
        /// The same exception object is only logged once (WPF raises Dispatcher and then AppDomain for it).
        /// </summary>
        public static string Write(string source, Exception exception, bool fatal)
        {
            try
            {
                if (Folder == null || exception == null)
                    return null;

                lock (_lock)
                {
                    if (ReferenceEquals(exception, _lastLogged))
                        return null;
                    if (!fatal && _nonFatalCount >= MaxNonFatalPerRun)
                        return null;

                    _lastLogged = exception;
                    if (!fatal)
                        _nonFatalCount++;

                    var now = DateTimeOffset.Now;
                    string text = Format(source, exception, fatal, now, AppVersion, OsDescription(),
                        Environment.UserName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

                    Directory.CreateDirectory(Folder);
                    string name = FilePrefix + now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".txt";
                    string path = Path.Combine(Folder, name);
                    File.WriteAllText(path, text, Encoding.UTF8);

                    Prune(Folder, MaxFiles);
                    return path;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Builds the file text. The user's name and profile path are replaced (exception messages can contain
        /// file paths), and the text is cut to <see cref="MaxFileChars"/>.
        /// </summary>
        public static string Format(string source, Exception exception, bool fatal, DateTimeOffset time,
            string appVersion, string os, string userName, string userProfile)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Flylet crash log");
            sb.Append("Time: ").AppendLine(time.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
            sb.Append("Version: ").AppendLine(appVersion);
            sb.Append("OS: ").AppendLine(os);
            sb.Append("Runtime: ").AppendLine(Environment.Version.ToString());
            sb.Append("Process: ").AppendLine(Environment.Is64BitProcess ? "64-bit" : "32-bit");
            sb.Append("Source: ").AppendLine(source);
            sb.Append("Fatal: ").AppendLine(fatal ? "yes" : "no");
            sb.AppendLine();
            sb.AppendLine(exception.ToString());

            string text = Scrub(sb.ToString(), userName, userProfile);
            if (text.Length > MaxFileChars)
                text = text.Substring(0, MaxFileChars) + Environment.NewLine + "[cut]";
            return text;
        }

        public static string Scrub(string text, string userName, string userProfile)
        {
            if (!string.IsNullOrEmpty(userProfile) && userProfile.Length > 3)
                text = text.Replace(userProfile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(userName) && userName.Length > 2)
                text = text.Replace(userName, "<user>", StringComparison.OrdinalIgnoreCase);
            return text;
        }

        /// <summary>Deletes all but the newest <paramref name="keep"/> crash files (names sort by time).</summary>
        public static void Prune(string folder, int keep)
        {
            var old = Directory.EnumerateFiles(folder, FilePrefix + "*.txt")
                .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
                .Skip(keep)
                .ToList();
            foreach (var file in old)
            {
                try { File.Delete(file); } catch { }
            }
        }

        /// <summary>Windows version with build and update number, e.g. "Microsoft Windows NT 10.0.26300.0 (UBR 1234)".</summary>
        private static string OsDescription()
        {
            string os = Environment.OSVersion.VersionString;
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                if (key?.GetValue("UBR") is int ubr)
                    os += " (UBR " + ubr.ToString(CultureInfo.InvariantCulture) + ")";
            }
            catch { }
            return os;
        }
    }
}
