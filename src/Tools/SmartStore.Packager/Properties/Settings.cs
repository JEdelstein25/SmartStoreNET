using System;
using System.IO;
using System.Text.Json;

namespace SmartStore.Packager.Properties
{
    /// <summary>
    /// The UI's last used paths, kept in a JSON file in the user's local application data
    /// (formerly app.config user settings, which .NET 10 no longer provides).
    /// </summary>
    internal sealed class Settings
    {
        private static readonly string _filePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartStore.Packager",
            "settings.json");

        public static Settings Default { get; } = new Settings();

        public string RootPath { get; set; }
        public string OutputPath { get; set; }

        public void Reload()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    var saved = JsonSerializer.Deserialize<Settings>(File.ReadAllText(_filePath));
                    RootPath = saved?.RootPath;
                    OutputPath = saved?.OutputPath;
                }
            }
            catch
            {
                // A corrupt settings file only loses the remembered paths.
            }
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath));
            File.WriteAllText(_filePath, JsonSerializer.Serialize(this));
        }
    }
}
