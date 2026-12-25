using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ScreenTranslate
{
    /// Sees every key press in the system; installed only while the trigger is on the keyboard.
    /// The handler must return at once: Windows waits for it before the key reaches any program.
    sealed class KeyboardHook : IDisposable
    {
        readonly Native.LowLevelProc callback;
        readonly Func<int, bool, bool> handler;
        readonly IntPtr hook;

        /// The handler gets the key code and whether it went down; it returns true to keep the event away from other programs.
        public KeyboardHook(Func<int, bool, bool> handler)
        {
            this.handler = handler;
            callback = OnKey;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, callback, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception();
        }

        IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var data = Marshal.PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
                bool ownReplay = (data.Flags & Native.LLKHF_INJECTED) != 0 && data.ExtraInfo == Native.OwnInputMarker;
                int message = (int)wParam;
                bool down = message == Native.WM_KEYDOWN || message == Native.WM_SYSKEYDOWN;
                if (!ownReplay && handler((int)data.Key, down)) return (IntPtr)1;
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        /// Sends the key press that was held back while waiting to see if a drag follows.
        public static void ReplayPress(int key)
        {
            var inputs = new[] { KeyInput(key, 0), KeyInput(key, Native.KEYEVENTF_KEYUP) };
            Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static Native.INPUT KeyInput(int key, uint flags)
        {
            bool extended;
            ushort scanCode = Native.ScanCodeOf(key, out extended);
            if (extended) flags |= Native.KEYEVENTF_EXTENDEDKEY;
            var keyboard = new Native.KEYBDINPUT { Key = (ushort)key, ScanCode = scanCode, Flags = flags, ExtraInfo = Native.OwnInputMarker };
            return new Native.INPUT { Type = Native.INPUT_KEYBOARD, Data = new Native.InputUnion { Keyboard = keyboard } };
        }

        public void Dispose()
        {
            Native.UnhookWindowsHookEx(hook);
        }
    }
}
