using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Перевод области экрана")]
[assembly: AssemblyProduct("ScreenTranslate")]
[assembly: AssemblyVersion("1.0.0.0")]
// Without this the runtime falls back to old defaults, including outdated TLS.
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace ScreenTranslate
{
    static class Program
    {
        const string InstanceName = "ScreenTranslate.SingleInstance";
        const string ShowSettingsSignal = "ScreenTranslate.ShowSettings";
        const string RegionSwitch = "--region";
        const string SettingsSwitch = "--settings";
        const char LanguageSeparator = ':';

        [STAThread]
        static int Main(string[] args)
        {
            bool region = args.Length >= 3 && args.Length <= 4 && args[0] == RegionSwitch;
            if (region) return TranslateRegionToFiles(args[1], args[2], args.Length == 4 ? args[3] : null);
            if (args.Length >= 2 && args.Length <= 3 && args[0] == SettingsSwitch) return ShowSettingsOnly(args[1], args.Length == 3 ? args[2] : null);

            bool first;
            using (var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsSignal))
            using (new Mutex(true, InstanceName, out first))
            {
                // The program has no window of its own, so starting it again is how a user asks "where is it?".
                if (!first)
                {
                    // Only the program the user has just started may bring a window to the front; this passes the right on.
                    Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                    showSettings.Set();
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    using (var app = new TrayApp(showSettings)) Application.Run(app);
                }
                catch (Win32Exception)
                {
                    MessageBox.Show(Texts.HookFailed, Texts.AppName);
                    return 1;
                }
            }
            return 0;
        }

        /// Look check: ScreenTranslate.exe --settings x,y [font]
        /// shows only the settings window at that screen point, without taking the focus and without saving anything.
        static int ShowSettingsOnly(string position, string font)
        {
            int[] n = position.Split(',').Select(int.Parse).ToArray();
            if (font != null) Theme.UseUiFont(font);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (Icon icon = AppIcons.Window())
            using (var window = new SettingsWindow(new Settings(), OcrReader.InstalledTags(), icon, false))
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(n[0], n[1]);
                Application.Run(window);
            }
            return 0;
        }

        /// Check without the mouse: ScreenTranslate.exe --region x,y,width,height folder [source:target]
        /// translates that screen area once and writes overlay.png and result.txt into the folder.
        static int TranslateRegionToFiles(string region, string folder, string languages)
        {
            int[] n = region.Split(',').Select(int.Parse).ToArray();
            LanguagePair pair = new Settings().Pair;
            if (languages != null)
            {
                string[] codes = languages.Split(LanguageSeparator);
                pair = new LanguagePair(codes[0], codes[1]);
            }
            var report = new StringBuilder();
            int exitCode = 0;
            try
            {
                using (OverlayContent content = Task.Run(() => Pipeline.RunAsync(new Rectangle(n[0], n[1], n[2], n[3]), pair)).GetAwaiter().GetResult())
                using (var picture = new Bitmap(content.Bounds.Width, content.Bounds.Height))
                {
                    using (var g = Graphics.FromImage(picture)) OverlayRenderer.Draw(g, content);
                    picture.Save(Path.Combine(folder, "overlay.png"), ImageFormat.Png);
                    report.AppendLine("ocr ms: " + content.OcrMs + ", translate ms: " + content.TranslateMs);
                    report.AppendLine("--- original").AppendLine(content.Original);
                    report.AppendLine("--- translation").AppendLine(content.Translation);
                    report.AppendLine("--- font: " + string.Join(", ", content.Blocks.Select(b => (b.Source.Bold ? "bold" : "regular") + (b.Source.Monospace ? " mono" : ""))));
                }
            }
            catch (PipelineException e)
            {
                report.AppendLine("failed: " + e.Message + (e.InnerException == null ? "" : " (" + e.InnerException.Message + ")"));
                exitCode = 1;
            }
            File.WriteAllText(Path.Combine(folder, "result.txt"), report.ToString(), Encoding.UTF8);
            return exitCode;
        }
    }
}
