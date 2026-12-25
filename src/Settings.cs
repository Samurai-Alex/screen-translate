using System;
using System.IO;

namespace ScreenTranslate
{
    /// The values match the Windows numbers of the side buttons (XBUTTON1, XBUTTON2).
    public enum TriggerButton { Back = 1, Forward = 2 }

    public sealed class Settings
    {
        const string ButtonKey = "button";
        const string AutostartKey = "autostart";
        const string On = "on";
        const string Off = "off";

        public TriggerButton Button = TriggerButton.Back;
        public bool Autostart = true;

        public static Settings Parse(string text)
        {
            var settings = new Settings();
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int split = line.IndexOf('=');
                if (split < 0) continue;
                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                TriggerButton button;
                if (key == ButtonKey && Enum.TryParse(value, true, out button) && Enum.IsDefined(typeof(TriggerButton), button))
                    settings.Button = button;
                else if (key == AutostartKey && (value == On || value == Off))
                    settings.Autostart = value == On;
            }
            return settings;
        }

        public string Serialize()
        {
            return ButtonKey + "=" + Button.ToString().ToLowerInvariant() + Environment.NewLine
                + AutostartKey + "=" + (Autostart ? On : Off) + Environment.NewLine;
        }

        public static Settings Load(string path)
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : new Settings();
        }

        public void Save(string path)
        {
            File.WriteAllText(path, Serialize());
        }
    }
}
