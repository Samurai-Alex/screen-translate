using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenTranslate
{
    static class Native
    {
        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_XBUTTONUP = 0x020C;
        public const int WM_HOTKEY = 0x0312;
        public const int WM_DPICHANGED = 0x02E0;
        public const uint LLMHF_INJECTED = 0x1;
        public const uint LLKHF_INJECTED = 0x10;
        public const int HighWordShift = 16;

        /// Marks the clicks and key presses this program sends itself, so its hooks do not catch them again.
        public static readonly UIntPtr OwnInputMarker = (UIntPtr)0x53544C31u;

        public const int WS_EX_TOPMOST = 0x8;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_LAYERED = 0x80000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const uint INPUT_MOUSE = 0;
        public const uint INPUT_KEYBOARD = 1;
        public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        public const uint MOUSEEVENTF_XDOWN = 0x0080;
        public const uint MOUSEEVENTF_XUP = 0x0100;
        public const uint KEYEVENTF_EXTENDEDKEY = 0x1;
        public const uint KEYEVENTF_KEYUP = 0x2;

        public const uint MOD_CONTROL = 0x2;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_ESCAPE = 0x1B;
        public const uint VK_C = 0x43;

        public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        public const uint ASFW_ANY = 0xFFFFFFFF;

        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        const int DWMWCP_ROUND = 2;
        const int DWMWA_BORDER_COLOR = 34;
        const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);
        const int ULW_ALPHA = 2;
        const byte AC_SRC_OVER = 0;
        const byte AC_SRC_ALPHA = 1;
        const byte FullyOpaque = 255;
        const uint MAPVK_VK_TO_VSC_EX = 4;
        const uint ScanCodeMask = 0xFF;
        const uint ExtendedPrefixMask = 0xFF00;
        const int KeyNameExtendedBit = 1 << 24;
        const int KeyNameCapacity = 64;
        const int KeyDownBit = 0x8000;
        const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;
        const int VK_PRIOR = 0x21, VK_DOWN = 0x28, VK_INSERT = 0x2D, VK_DELETE = 0x2E, VK_DIVIDE = 0x6F, VK_NUMLOCK = 0x90;

        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const int ClassNameCapacity = 256;
        const int PathCapacity = 1024;
        const int EM_SETCUEBANNER = 0x1501;
        const string DarkControlTheme = "DarkMode_Explorer";

        const uint MONITOR_DEFAULTTONEAREST = 2;
        const int MDT_EFFECTIVE_DPI = 0;
        const float DefaultDpi = 96f;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT Point;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int Dx;
            public int Dy;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint Key;
            public uint ScanCode;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort Key;
            public ushort ScanCode;
            public uint Flags;
            public uint Time;
            public UIntPtr ExtraInfo;
        }

        /// Mouse input is the largest member of the native union, so the union has the right size.
        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT Mouse;
            [FieldOffset(0)] public KEYBDINPUT Keyboard;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint Type;
            public InputUnion Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public Rectangle ToRectangle()
            {
                return Rectangle.FromLTRB(Left, Top, Right, Bottom);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MONITORINFO
        {
            public int Size;
            public RECT Monitor;
            public RECT Work;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SIZE
        {
            public int Width;
            public int Height;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BLENDFUNCTION
        {
            public byte Operation;
            public byte Flags;
            public byte Alpha;
            public byte Format;
        }

        public delegate IntPtr LowLevelProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int hookId, LowLevelProc callback, IntPtr module, uint threadId);

        [DllImport("user32.dll")]
        public static extern bool UnhookWindowsHookEx(IntPtr hook);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string name);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint count, INPUT[] inputs, int size);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr window, int id);

        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);

        [DllImport("user32.dll")]
        public static extern bool AllowSetForegroundWindow(uint processId);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        static extern uint MapVirtualKey(uint code, uint mapType);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetKeyNameText(int lParam, StringBuilder name, int capacity);

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr window, string application, string idList);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(POINT point, uint flags);

        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr window);

        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr window, IntPtr dc);

        [DllImport("gdi32.dll")]
        static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr dc, IntPtr item);

        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr item);

        [DllImport("user32.dll")]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref POINT position, ref SIZE size,
            IntPtr sourceDc, ref POINT sourcePoint, int colorKey, ref BLENDFUNCTION blend, int flags);

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window, out RECT rect);

        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr window);

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

        [DllImport("user32.dll")]
        static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);

        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr handle);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string lParam);

        /// The window the user works in right now; zero for a moment while windows change places.
        public static IntPtr ForegroundWindow()
        {
            return GetForegroundWindow();
        }

        /// Where a window and its monitor are, whether it is maximized, and its window class.
        public static bool TryDescribe(IntPtr window, out Rectangle bounds, out Rectangle monitor, out bool maximized, out string className)
        {
            bounds = monitor = Rectangle.Empty;
            maximized = false;
            className = "";
            RECT rect;
            var info = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) };
            if (window == IntPtr.Zero || !GetWindowRect(window, out rect)) return false;
            if (!GetMonitorInfo(MonitorFromWindow(window, MONITOR_DEFAULTTONEAREST), ref info)) return false;
            var name = new StringBuilder(ClassNameCapacity);
            GetClassName(window, name, name.Capacity);
            bounds = rect.ToRectangle();
            monitor = info.Monitor.ToRectangle();
            maximized = IsZoomed(window);
            className = name.ToString();
            return true;
        }

        /// The exe file of the program that owns a window; null when Windows does not tell.
        public static string ProcessPathOf(IntPtr window)
        {
            uint processId;
            GetWindowThreadProcessId(window, out processId);
            IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (process == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(PathCapacity);
                int size = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
            }
            finally
            {
                CloseHandle(process);
            }
        }

        /// Dark scroll bars for a list in a dark window. Older Windows 10 builds keep the light ones.
        public static void UseDarkScrollBars(IntPtr control)
        {
            SetWindowTheme(control, DarkControlTheme, null);
        }

        /// The grey prompt shown in an empty text box.
        public static void SetPrompt(IntPtr textBox, string prompt)
        {
            SendMessage(textBox, EM_SETCUEBANNER, IntPtr.Zero, prompt);
        }

        /// The modifiers held right now. Inside a keyboard hook this is the state before the key being handled.
        public static KeyModifiers HeldModifiers()
        {
            KeyModifiers held = KeyModifiers.None;
            if ((GetAsyncKeyState(VK_CONTROL) & KeyDownBit) != 0) held |= KeyModifiers.Ctrl;
            if ((GetAsyncKeyState(VK_MENU) & KeyDownBit) != 0) held |= KeyModifiers.Alt;
            if ((GetAsyncKeyState(VK_SHIFT) & KeyDownBit) != 0) held |= KeyModifiers.Shift;
            return held;
        }

        /// The hardware code of a key; extended is set for the keys that share a code with the number pad.
        public static ushort ScanCodeOf(int key, out bool extended)
        {
            uint code = MapVirtualKey((uint)key, MAPVK_VK_TO_VSC_EX);
            // Windows answers with the number-pad twin for the arrows and their neighbours, so those are named here.
            bool navigation = (key >= VK_PRIOR && key <= VK_DOWN) || key == VK_INSERT || key == VK_DELETE;
            extended = (code & ExtendedPrefixMask) != 0 || navigation || key == VK_DIVIDE || key == VK_NUMLOCK;
            return (ushort)(code & ScanCodeMask);
        }

        /// The name Windows prints for a key ("Caps Lock", "F8"); null when it has none.
        public static string KeyName(int key)
        {
            bool extended;
            int lParam = ScanCodeOf(key, out extended) << HighWordShift;
            if (lParam == 0) return null;
            if (extended) lParam |= KeyNameExtendedBit;
            var name = new StringBuilder(KeyNameCapacity);
            return GetKeyNameText(lParam, name, name.Capacity) > 0 ? name.ToString() : null;
        }

        /// Dark title bar, to match the dark window below it. Older Windows 10 builds ignore this.
        public static void UseDarkTitleBar(IntPtr window)
        {
            int on = 1;
            DwmSetWindowAttribute(window, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        }

        /// Round corners without the system frame for a window that has no title bar.
        /// Windows 10 ignores this: there every window is square.
        public static void RoundCorners(IntPtr window)
        {
            int round = DWMWCP_ROUND, noFrame = DWMWA_COLOR_NONE;
            DwmSetWindowAttribute(window, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            DwmSetWindowAttribute(window, DWMWA_BORDER_COLOR, ref noFrame, sizeof(int));
        }

        /// Makes a picture with see-through pixels the whole content of a layered window, at that place of the screen.
        public static void ShowLayered(IntPtr window, Bitmap picture, Point position)
        {
            IntPtr screen = GetDC(IntPtr.Zero);
            IntPtr memory = CreateCompatibleDC(screen);
            IntPtr bitmap = picture.GetHbitmap(Color.FromArgb(0));
            IntPtr previous = SelectObject(memory, bitmap);
            try
            {
                var to = new POINT { X = position.X, Y = position.Y };
                var from = new POINT();
                var size = new SIZE { Width = picture.Width, Height = picture.Height };
                var blend = new BLENDFUNCTION { Operation = AC_SRC_OVER, Alpha = FullyOpaque, Format = AC_SRC_ALPHA };
                UpdateLayeredWindow(window, screen, ref to, ref size, memory, ref from, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                SelectObject(memory, previous);
                DeleteObject(bitmap);
                DeleteDC(memory);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        /// 1.0 on a monitor at 100 % scale, 1.5 at 150 %.
        public static float DpiScaleAt(Point screenPoint)
        {
            uint dpiX, dpiY;
            IntPtr monitor = MonitorFromPoint(new POINT { X = screenPoint.X, Y = screenPoint.Y }, MONITOR_DEFAULTTONEAREST);
            return GetDpiForMonitor(monitor, MDT_EFFECTIVE_DPI, out dpiX, out dpiY) == 0 ? dpiX / DefaultDpi : 1f;
        }
    }
}
