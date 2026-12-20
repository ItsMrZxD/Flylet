using Flylet.Core.Interop;
using Flylet.Core.Utilities;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading.Tasks;
using static Flylet.Core.Interop.NativeMethods;

namespace Flylet.Core.AppInformation
{
    internal class SourceDesktopAppInfo : SourceAppInfo
    {
        public SourceDesktopAppInfo(SourceAppInfoData data)
        {
            Data = data;
        }

        public override event EventHandler InfoFetched;

        private Process sourceProcess;

        public override void Activate()
        {
            if (sourceProcess == null)
                return;

            IntPtr hWnd = IsWindow(Data.MainWindowHandle)
                ? Data.MainWindowHandle : sourceProcess.MainWindowHandle;

            ActivateWindow(hWnd);
        }

        public override async void FetchInfosAsync()
        {
            await Task.Run(() =>
            {
                try
                {
                    if (Data.DataType == SourceAppInfoDataType.FromAppUserModelId)
                    {
                        var processName = Data.AppUserModelId[..^4];
                        var processes = Process.GetProcessesByName(processName);

                        if (processes?.Length > 0)
                        {
                            sourceProcess = processes[0];
                        }
                    }
                    else if (Data.DataType == SourceAppInfoDataType.FromProcessId)
                    {
                        sourceProcess = Process.GetProcessById((int)Data.ProcessId);
                    }
                }
                catch { }

                if (sourceProcess == null)
                    return;

                // Process.MainModule throws for apps running as administrator, so look the path up with limited access
                string path = null;
                try
                {
                    path = GetProcessImagePath((uint)sourceProcess.Id);
                }
                catch { }

                try
                {
                    DisplayName = FileVersionInfo.GetVersionInfo(path).FileDescription;
                }
                catch { }

                // The icon and the bitmap are Windows drawing objects: closed here, not left for the garbage collector
                Bitmap bitmap = null;
                try
                {
                    var ie = new IconExtractor(path);
                    using var icon = ie.GetIcon(0);
                    bitmap = icon.ToBitmap();
                }
                catch { }

                // A blank picture when the program's icon can't be read
                // This method is async void: an error here would reach the UI thread and end Flylet
                try
                {
                    bitmap ??= new Bitmap(16, 16);
                    using (bitmap)
                    {
                        MemoryStream memoryStream = new();
                        bitmap.Save(memoryStream, ImageFormat.Png);
                        memoryStream.Seek(0, SeekOrigin.Begin);

                        LogoStream = memoryStream;
                    }
                }
                catch { }
            });

            InfoFetched?.Invoke(this, null);
        }

        protected override void Disconnect()
        {
            base.Disconnect();

            sourceProcess?.Dispose();
            sourceProcess = null;
        }

        #region Window activation things

        internal static void ActivateWindow(IntPtr hWnd)
        {
            if (hWnd != IntPtr.Zero)
            {
                if (GetWindowSizeState(hWnd) == WindowSizeState.Minimized)
                {
                    ShowWindowAsync(hWnd, ShowWindowCommands.Restore);
                }

                SetForegroundWindow(hWnd);
                FlashWindow(hWnd, true);
            }
        }

        private static WindowSizeState GetWindowSizeState(IntPtr hWnd)
        {
            GetWindowPlacement(hWnd, out WINDOWPLACEMENT placement);

            return placement.ShowCmd switch
            {
                ShowWindowCommands.Normal => WindowSizeState.Normal,
                ShowWindowCommands.Minimize or ShowWindowCommands.ShowMinimized => WindowSizeState.Minimized,
                ShowWindowCommands.Maximize => WindowSizeState.Maximized,
                _ => WindowSizeState.Unknown,
            };
        }

        private enum WindowSizeState
        {
            Normal,
            Minimized,
            Maximized,
            Unknown,
        }

        #endregion
    }
}
