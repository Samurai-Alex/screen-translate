using System;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    /// Decides where the trigger is left alone: full-screen programs (games, video) and the programs the user named.
    public static class AutoPause
    {
        const string ExeSuffix = ".exe";
        static readonly char[] ListSeparators = { ',', ';' };
        static readonly char[] FolderSeparators = { '\\', '/' };
        // The desktop and the taskbar cover a whole monitor too.
        static readonly string[] ShellClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        /// "Game.exe, other" gives "game" and "other".
        public static string[] ParseApps(string list)
        {
            return list.Split(ListSeparators).Select(NameOf).Where(name => name.Length > 0).Distinct().ToArray();
        }

        /// The name of a program without its folder and ".exe", in lower case.
        public static string NameOf(string pathOrName)
        {
            string name = pathOrName.Trim().Trim('"');
            name = name.Substring(name.LastIndexOfAny(FolderSeparators) + 1).ToLowerInvariant();
            return name.EndsWith(ExeSuffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - ExeSuffix.Length) : name;
        }

        /// A maximized window also covers a monitor that has no taskbar, but it is ordinary work, not a game.
        public static bool IsFullscreen(Rectangle window, Rectangle monitor, bool maximized, string className)
        {
            return !maximized && window.Contains(monitor) && Array.IndexOf(ShellClasses, className) < 0;
        }
    }
}
