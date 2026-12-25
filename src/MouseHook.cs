using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;

namespace ScreenTranslate
{
    enum MouseEventKind { Move, TriggerDown, TriggerUp, OtherButtonDown }

    /// Sees every mouse event in the system. The handler must return at once:
    /// Windows waits for it before the cursor moves.
    sealed class MouseHook : IDisposable
    {
        // Marks the clicks this program sends itself, so they are not caught again.
        static readonly UIntPtr ReplayMarker = (UIntPtr)0x53544C31u;
        const int HighWordShift = 16;

        readonly Native.LowLevelMouseProc callback;
        readonly Func<MouseEventKind, Point, bool> handler;
        readonly IntPtr hook;

        public TriggerButton Trigger;

        /// The handler returns true to keep the event away from other programs.
        public MouseHook(Func<MouseEventKind, Point, bool> handler)
        {
            this.handler = handler;
            callback = OnMouse;
            hook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, callback, Native.GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new Win32Exception();
        }

        IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var data = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
                bool ownReplay = (data.Flags & Native.LLMHF_INJECTED) != 0 && data.ExtraInfo == ReplayMarker;
                MouseEventKind? kind = ownReplay ? null : Classify((int)wParam, data.MouseData);
                if (kind.HasValue && handler(kind.Value, CursorPosition())) return (IntPtr)1;
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        /// The real cursor position. The position inside the hook data is not used: for moves sent by
        /// other programs (tablet and remote-control drivers, mouse utilities) it was seen to be wrong.
        /// During a move this is the place just before it, which is close enough; for a button it is exact.
        static Point CursorPosition()
        {
            Native.POINT point;
            Native.GetCursorPos(out point);
            return new Point(point.X, point.Y);
        }

        MouseEventKind? Classify(int message, uint mouseData)
        {
            switch (message)
            {
                case Native.WM_MOUSEMOVE:
                    return MouseEventKind.Move;
                case Native.WM_LBUTTONDOWN:
                case Native.WM_RBUTTONDOWN:
                case Native.WM_MBUTTONDOWN:
                    return MouseEventKind.OtherButtonDown;
                case Native.WM_XBUTTONDOWN:
                    return IsTrigger(mouseData) ? MouseEventKind.TriggerDown : MouseEventKind.OtherButtonDown;
                case Native.WM_XBUTTONUP:
                    return IsTrigger(mouseData) ? MouseEventKind.TriggerUp : (MouseEventKind?)null;
                default:
                    return null;
            }
        }

        bool IsTrigger(uint mouseData)
        {
            return (mouseData >> HighWordShift) == (uint)Trigger;
        }

        /// Sends the side-button click that was held back while waiting to see if a drag follows.
        public void ReplayClick()
        {
            var inputs = new[] { ButtonInput(Native.MOUSEEVENTF_XDOWN), ButtonInput(Native.MOUSEEVENTF_XUP) };
            Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        Native.INPUT ButtonInput(uint flags)
        {
            return new Native.INPUT
            {
                Type = Native.INPUT_MOUSE,
                Mouse = new Native.MOUSEINPUT { MouseData = (uint)Trigger, Flags = flags, ExtraInfo = ReplayMarker },
            };
        }

        public void Dispose()
        {
            Native.UnhookWindowsHookEx(hook);
        }
    }
}
