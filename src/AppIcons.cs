using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// The icons built into the exe (assets\*.ico, drawn by tools\make-icons.ps1).
    static class AppIcons
    {
        const string ActiveFile = "app.ico";
        const string PausedFile = "paused.ico";

        /// At the size of the tray; grey while the program is paused.
        public static Icon Tray(bool paused)
        {
            using (Stream file = Open(paused ? PausedFile : ActiveFile))
                return new Icon(file, SystemInformation.SmallIconSize);
        }

        /// All sizes: a window picks one for its title bar and one for the taskbar.
        public static Icon Window()
        {
            using (Stream file = Open(ActiveFile))
                return new Icon(file);
        }

        static Stream Open(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }
    }
}
