using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Input;
using System.Windows.Threading;
using static Flylet.Core.Interop.NativeMethods;

namespace Flylet.Core.Interop
{
    /// <summary>
    /// What the keyboard looked like when the key was pressed, read on the hook thread before Windows
    /// handled the key (by the time the UI thread runs, a lock key has already flipped).
    /// </summary>
    public readonly struct KeyHookState
    {
        public KeyHookState(bool wasToggled, ModifierKeys modifiers)
        {
            WasToggled = wasToggled;
            Modifiers = modifiers;
        }

        /// <summary>The key's toggle state (Caps Lock on, etc.) before this press.</summary>
        public bool WasToggled { get; }

        /// <summary>Ctrl, Shift, Alt and Windows keys held down at the time of the press.</summary>
        public ModifierKeys Modifiers { get; }
    }

    /// <summary>
    /// A low-level keyboard hook that's only installed while something listens to it (the lock keys flyout).
    /// Every key press on the PC waits for this hook, so it runs on its own thread with its own message loop:
    /// a busy UI thread no longer delays typing everywhere, and Windows no longer drops the hook for being slow.
    /// The events are raised on the UI thread (the one that created this object), in order.
    /// Subscribe and unsubscribe on the UI thread.
    /// </summary>
    public class KeyboardHook
    {
        private KeyDownEventHandler keyDown;

        public event KeyDownEventHandler KeyDown
        {
            add { keyDown += value; UpdateHook(); }
            remove { keyDown -= value; UpdateHook(); }
        }

        public delegate void KeyDownEventHandler(Key key, int virtualKey, KeyHookState state);

        private KeyUpEventHandler keyUp;

        public event KeyUpEventHandler KeyUp
        {
            add { keyUp += value; UpdateHook(); }
            remove { keyUp -= value; UpdateHook(); }
        }

        public delegate void KeyUpEventHandler(Key key, int virtualKey);

        private const int WH_KEYBOARD_LL = 13;
        private const int HC_ACTION = 0;
        private const int WM_KEYDOWN = 0x100;
        private const int WM_KEYUP = 0x101;
        private const int WM_SYSKEYDOWN = 0x104;
        private const int WM_SYSKEYUP = 0x105;
        private const uint WM_QUIT = 0x12;
        private const uint PM_NOREMOVE = 0;

        private const int VK_SHIFT = 0x10;
        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        private readonly LowLevelKeyboardProc _procDelegate;
        private readonly Dispatcher dispatcher;

        // The running hook thread's id, 0 when none. Only touched on the UI thread.
        private uint hookThreadId;

        #region Properties

        /// <summary>The key held down right now, as last seen by the UI thread.</summary>
        public Key? CurrentKey { get; private set; }

        #endregion

        public KeyboardHook()
        {
            _procDelegate = KeyboardProc;
            dispatcher = Dispatcher.CurrentDispatcher;
        }

        private void UpdateHook()
        {
            bool needed = keyDown != null || keyUp != null;

            if (needed && hookThreadId == 0)
            {
                hookThreadId = StartHookThread();
            }
            else if (!needed && hookThreadId != 0)
            {
                // The thread unhooks and ends once its loop sees WM_QUIT
                PostThreadMessage(hookThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                hookThreadId = 0;
                CurrentKey = null;
            }
        }

        private uint StartHookThread()
        {
            uint threadId = 0;
            using var ready = new ManualResetEventSlim();

            var thread = new Thread(() =>
            {
                // Makes the thread's message queue, so WM_QUIT can be posted to it right away
                PeekMessage(out _, IntPtr.Zero, 0, 0, PM_NOREMOVE);
                threadId = GetCurrentThreadId();

                IntPtr hook = SetWindowsHookEx(WH_KEYBOARD_LL, _procDelegate, GetModuleHandle(null), 0);
                ready.Set();

                // Throwing here used to crash Flylet at startup; without the hook only the lock keys flyout is missing
                if (hook == IntPtr.Zero)
                {
                    System.Diagnostics.Debug.WriteLine($"{nameof(KeyboardHook)}: Could not set keyboard hook");
                    return;
                }

                try
                {
                    // The hook is called through this loop; 0 = WM_QUIT, -1 = error
                    while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        DispatchMessage(ref msg);
                    }
                }
                finally
                {
                    UnhookWindowsHookEx(hook);
                }
            })
            {
                IsBackground = true,
                Name = "Flylet keyboard hook",
                // Above normal like a UI thread: every key press on the PC waits for this one
                Priority = ThreadPriority.AboveNormal
            };
            thread.Start();

            ready.Wait(2000);
            return threadId;
        }

        // Runs on the hook thread. Must return quickly and never throw (an exception here would end Flylet).
        private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode == HC_ACTION)
                {
                    bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    bool up = wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP;

                    if (down || up)
                    {
                        int vkcode = (int)Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam).vkCode;
                        var key = KeyInterop.KeyFromVirtualKey(vkcode);

                        if (down)
                        {
                            var state = new KeyHookState((GetKeyState(vkcode) & 1) != 0, ReadModifiers());
                            // These run later on the UI thread, outside this try: a listener's error would end Flylet
                            dispatcher.BeginInvoke(() =>
                            {
                                CurrentKey = key;
                                try { keyDown?.Invoke(key, vkcode, state); }
                                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"{nameof(KeyboardHook)}: {ex.Message}"); }
                            });
                        }
                        else
                        {
                            dispatcher.BeginInvoke(() =>
                            {
                                CurrentKey = null;
                                try { keyUp?.Invoke(key, vkcode); }
                                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"{nameof(KeyboardHook)}: {ex.Message}"); }
                            });
                        }
                    }
                }
            }
            catch
            {
            }

            return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
        }

        private static ModifierKeys ReadModifiers()
        {
            static bool Held(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

            var modifiers = ModifierKeys.None;
            if (Held(VK_CONTROL)) modifiers |= ModifierKeys.Control;
            if (Held(VK_SHIFT)) modifiers |= ModifierKeys.Shift;
            if (Held(VK_MENU)) modifiers |= ModifierKeys.Alt;
            if (Held(VK_LWIN) || Held(VK_RWIN)) modifiers |= ModifierKeys.Windows;
            return modifiers;
        }

        #region Native

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        #endregion
    }
}
