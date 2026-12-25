using System;
using System.IO;

namespace ScreenTranslate
{
    public sealed class Settings
    {
        const string TriggerKey = "trigger";
        const string AutostartKey = "autostart";
        const string SourceKey = "source";
        const string TargetKey = "target";
        const string On = "on";
        const string Off = "off";

        public Trigger Trigger = Trigger.Default;
        public bool Autostart = true;
        public string Source = Languages.DefaultSource;
        public string Target = Languages.DefaultTarget;

        public LanguagePair Pair { get { return new LanguagePair(Source, Target); } }

        public static Settings Parse(string text)
        {
            var settings = new Settings();
            foreach (string line in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int split = line.IndexOf('=');
                if (split < 0) continue;
                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                Trigger trigger;
                if (key == TriggerKey && Trigger.TryParse(value, out trigger))
                    settings.Trigger = trigger;
                else if (key == AutostartKey && (value == On || value == Off))
                    settings.Autostart = value == On;
                else if (key == SourceKey && Languages.IsCode(value))
                    settings.Source = value;
                else if (key == TargetKey && Array.IndexOf(Languages.Targets, value) >= 0)
                    settings.Target = value;
            }
            return settings;
        }

        public string Serialize()
        {
            return TriggerKey + "=" + Trigger + Environment.NewLine
                + AutostartKey + "=" + (Autostart ? On : Off) + Environment.NewLine
                + SourceKey + "=" + Source + Environment.NewLine
                + TargetKey + "=" + Target + Environment.NewLine;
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
