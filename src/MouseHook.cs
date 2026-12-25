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
        readonly Native.LowLevelProc callback;
        readonly Func<MouseEventKind, Point, bool> handler;
        readonly IntPtr hook;

        /// None when the trigger is on the keyboard.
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
                bool ownReplay = (data.Flags & Native.LLMHF_INJECTED) != 0 && data.ExtraInfo == Native.OwnInputMarker;
                MouseEventKind? kind = ownReplay ? null : Classify((int)wParam, data.MouseData);
                if (kind.HasValue && handler(kind.Value, CursorPosition())) return (IntPtr)1;
            }
            return Native.CallNextHookEx(hook, code, wParam, lParam);
        }

        /// The real cursor position. The position inside the hook data is not used: for moves sent by
        /// other programs (tablet and remote-control drivers, mouse utilities) it was seen to be wrong.
        /// During a move this is the place just before it, which is close enough; for a button it is exact.
        public static Point CursorPosition()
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
                    return MouseEventKind.OtherButtonDown;
                case Native.WM_MBUTTONDOWN:
                    return Trigger == TriggerButton.Middle ? MouseEventKind.TriggerDown : MouseEventKind.OtherButtonDown;
                case Native.WM_MBUTTONUP:
                    return Trigger == TriggerButton.Middle ? MouseEventKind.TriggerUp : (MouseEventKind?)null;
                case Native.WM_XBUTTONDOWN:
                    return IsSideTrigger(mouseData) ? MouseEventKind.TriggerDown : MouseEventKind.OtherButtonDown;
                case Native.WM_XBUTTONUP:
                    return IsSideTrigger(mouseData) ? MouseEventKind.TriggerUp : (MouseEventKind?)null;
                default:
                    return null;
            }
        }

        bool IsSideTrigger(uint mouseData)
        {
            return Trigger != TriggerButton.Middle && (mouseData >> Native.HighWordShift) == (uint)Trigger;
        }

        /// Sends the click that was held back while waiting to see if a drag follows.
        public void ReplayClick()
        {
            bool middle = Trigger == TriggerButton.Middle;
            // Windows wants the button number only for the side buttons.
            uint number = middle ? 0 : (uint)Trigger;
            var inputs = new[]
            {
                ButtonInput(middle ? Native.MOUSEEVENTF_MIDDLEDOWN : Native.MOUSEEVENTF_XDOWN, number),
                ButtonInput(middle ? Native.MOUSEEVENTF_MIDDLEUP : Native.MOUSEEVENTF_XUP, number),
            };
            Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Native.INPUT)));
        }

        static Native.INPUT ButtonInput(uint flags, uint number)
        {
            var mouse = new Native.MOUSEINPUT { MouseData = number, Flags = flags, ExtraInfo = Native.OwnInputMarker };
            return new Native.INPUT { Type = Native.INPUT_MOUSE, Data = new Native.InputUnion { Mouse = mouse } };
        }

        public void Dispose()
        {
            Native.UnhookWindowsHookEx(hook);
        }
    }
}
