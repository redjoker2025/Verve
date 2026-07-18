using System;
using System.IO;
using Newtonsoft.Json;
using Dorso.Core;
using Microsoft.Extensions.Logging;

namespace Dorso.Services
{
    public class SettingsManager
    {
        private readonly string _settingsPath;

        public SettingsManager()
        {
            _settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Dorso",
                "settings.json"
            );
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        public AppSettings LoadSettings()
        {
            try
            {
                if (!File.Exists(_settingsPath))
                {
                    Logger.LogInformation("No settings file found, using defaults");
                    return CreateDefaultSettings();
                }

                var json = File.ReadAllText(_settingsPath);
                var settings = JsonConvert.DeserializeObject<AppSettings>(json);

                if (settings == null)
                {
                    Logger.LogWarning("Failed to deserialize settings, using defaults");
                    return CreateDefaultSettings();
                }

                // 修复可能的 null 字段（兼容旧版配置）
                if (settings.ActiveProfile == null)
                {
                    settings.ActiveProfile = new SettingsProfile();
                }
                if (settings.ToggleShortcut == null)
                {
                    settings.ToggleShortcut = KeyboardShortcut.DefaultShortcut;
                }

                Logger.LogInformation("Settings loaded from {Path}", _settingsPath);
                return settings;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error loading settings");
                return CreateDefaultSettings();
            }
        }

        public void SaveSettings(AppSettings settings)
        {
            try
            {
                var directory = Path.GetDirectoryName(_settingsPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                File.WriteAllText(_settingsPath, json);

                Logger.LogInformation("Settings saved to {Path}", _settingsPath);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error saving settings");
            }
        }

        private AppSettings CreateDefaultSettings()
        {
            return new AppSettings
            {
                IsEnabled = true,
                IsCalibrated = false,
                PreferredSource = TrackingSource.Camera,
                TrackingMode = TrackingMode.CameraOnly,
                ToggleShortcut = KeyboardShortcut.DefaultShortcut,
                BlurWhenAway = false,
                ShowInTaskbar = false,
                ActiveProfile = new SettingsProfile
                {
                    Name = "Default",
                    Intensity = 0.5,            // 从 1.0 降到 0.5
                    DeadZone = 0.15,            // 从 0.03 增到 0.15
                    WarningOnsetDelay = 3.0,    // 从 0 增到 3 秒
                    WarningMode = WarningMode.Overlay,
                    DetectionMode = DetectionMode.Balanced
                }
            };
        }
    }
}
