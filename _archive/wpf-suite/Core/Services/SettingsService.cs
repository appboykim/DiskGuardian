using System;
using System.IO;
using System.Text.Json;
using DiskGuardian.Core.Models;

namespace DiskGuardian.Core.Services
{
    public class SettingsService
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private readonly string _configDirectory;
        private readonly string _settingsPath;
        private readonly string _updateManifestPath;

        public SettingsService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            _configDirectory = Path.Combine(appData, "DiskGuardian", "Config");
            _settingsPath = Path.Combine(_configDirectory, "settings.json");
            _updateManifestPath = Path.Combine(_configDirectory, "update-manifest.json");
        }

        public string SettingsPath => _settingsPath;
        public string UpdateManifestPath => _updateManifestPath;

        public GlobalSettings Load()
        {
            if (!File.Exists(_settingsPath))
            {
                return new GlobalSettings();
            }

            try
            {
                string json = File.ReadAllText(_settingsPath);
                return JsonSerializer.Deserialize<GlobalSettings>(json, JsonOptions) ?? new GlobalSettings();
            }
            catch
            {
                return new GlobalSettings();
            }
        }

        public void Save(GlobalSettings settings)
        {
            Directory.CreateDirectory(_configDirectory);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
        }

        public UpdateManifest? ReadUpdateManifest()
        {
            if (!File.Exists(_updateManifestPath))
            {
                return null;
            }

            string json = File.ReadAllText(_updateManifestPath);
            return JsonSerializer.Deserialize<UpdateManifest>(json, JsonOptions);
        }
    }
}
