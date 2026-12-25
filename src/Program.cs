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
        const string RegionSwitch = "--region";

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 3 && args[0] == RegionSwitch) return TranslateRegionToFiles(args[1], args[2]);

            bool first;
            using (new Mutex(true, InstanceName, out first))
            {
                if (!first) return 0;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                try
                {
                    using (var app = new TrayApp()) Application.Run(app);
                }
                catch (Win32Exception)
                {
                    MessageBox.Show(Texts.HookFailed, Texts.AppName);
                    return 1;
                }
            }
            return 0;
        }

        /// Check without the mouse: ScreenTranslate.exe --region x,y,width,height folder
        /// translates that screen area once and writes overlay.png and result.txt into the folder.
        static int TranslateRegionToFiles(string region, string folder)
        {
            int[] n = region.Split(',').Select(int.Parse).ToArray();
            var report = new StringBuilder();
            int exitCode = 0;
            try
            {
                using (OverlayContent content = Task.Run(() => Pipeline.RunAsync(new Rectangle(n[0], n[1], n[2], n[3]))).GetAwaiter().GetResult())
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
