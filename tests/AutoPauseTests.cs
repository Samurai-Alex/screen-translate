using System.Drawing;

namespace ScreenTranslate.Tests
{
    public static class AutoPauseTests
    {
        static readonly Rectangle Monitor = new Rectangle(0, 0, 1920, 1080);
        const string GameClass = "UnrealWindow";

        public static void WindowOverTheWholeMonitorIsFullscreen()
        {
            Check.True(AutoPause.IsFullscreen(Monitor, Monitor, false, GameClass), "exactly the monitor");
            Check.True(AutoPause.IsFullscreen(new Rectangle(-1, -1, 1922, 1082), Monitor, false, GameClass), "a little larger");
        }

        public static void OrdinaryWindowIsNotFullscreen()
        {
            Check.True(!AutoPause.IsFullscreen(new Rectangle(100, 100, 800, 600), Monitor, false, GameClass), "small window");
            Check.True(!AutoPause.IsFullscreen(new Rectangle(0, 0, 1920, 1032), Monitor, false, GameClass), "leaves the taskbar free");
        }

        public static void MaximizedWindowOnAMonitorWithoutTaskbarIsNotFullscreen()
        {
            Check.True(!AutoPause.IsFullscreen(new Rectangle(-8, -8, 1936, 1096), Monitor, true, "Chrome_WidgetWin_1"), "maximized");
        }

        public static void DesktopAndTaskbarAreNotFullscreen()
        {
            foreach (string shell in new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                Check.True(!AutoPause.IsFullscreen(Monitor, Monitor, false, shell), shell);
        }

        public static void AppListIsReadLoosely()
        {
            Check.Equal("game|photoshop|vlc", string.Join("|", AutoPause.ParseApps(" Game.EXE, photoshop ;; \"C:\\Tools\\vlc.exe\" , game.exe")));
            Check.Equal(0, AutoPause.ParseApps("").Length, "empty list");
            Check.Equal(0, AutoPause.ParseApps(" , ").Length, "only separators");
        }

        public static void ProgramNameComesFromItsPath()
        {
            Check.Equal("palworld-win64-shipping", AutoPause.NameOf(@"D:\Games\Palworld\Palworld-Win64-Shipping.exe"));
            Check.Equal("notes.exe.old", AutoPause.NameOf("notes.exe.old"));
        }

        public static void PauseSettingsRoundTrip()
        {
            var defaults = Settings.Parse("");
            Check.True(defaults.PauseInFullscreen, "on by default");
            Check.Equal("", defaults.PausedApps);
            var s = new Settings { PauseInFullscreen = false, PausedApps = "game.exe, vlc" };
            var parsed = Settings.Parse(s.Serialize());
            Check.True(!parsed.PauseInFullscreen, "off kept");
            Check.Equal("game.exe, vlc", parsed.PausedApps);
        }

        public static void LineBreaksCannotEnterThePausedAppsLine()
        {
            var s = new Settings { PausedApps = "a\r\nautostart=off" };
            var parsed = Settings.Parse(s.Serialize());
            Check.True(parsed.Autostart, "the pasted line break did not become a setting");
        }
    }
}
