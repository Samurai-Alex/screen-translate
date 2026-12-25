using System;
using System.IO;

namespace ScreenTranslate
{
    /// The user's own folder for what the program remembers. Next to the exe it could not be written in Program Files.
    static class DataFolder
    {
        const string FolderName = "ScreenTranslate";

        public static string PathOf(string fileName)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), FolderName);
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, fileName);
        }
    }
}
