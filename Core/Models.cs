using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace Dorso.Core
{
    public enum AppState
    {
        Disabled,
        Setup,
        Calibrating,
        Monitoring,
        Paused
    }

    public enum TrackingSource
    {
        Camera,
        AirPods
    }

    public enum TrackingMode
    {
        CameraOnly,
        AirPodsOnly,
        Automatic
    }

    public enum WarningMode
    {
        Blur,
        Overlay
    }

    public enum DetectionMode
    {
        PowerSaving,
        Balanced,
        HighPerformance
    }

    public enum MenuBarIcon
    {
        Good,
        Bad,
        Away,
        Paused,
        Calibrating
    }

    public class PostureReading
    {
        public DateTime Timestamp { get; set; }
        public double NormalizedY { get; set; }
        public bool IsSlouching { get; set; }
        public bool IsAway { get; set; } = false;
        public double Confidence { get; set; }

        public static PostureReading Away()
        {
            return new PostureReading
            {
                Timestamp = DateTime.UtcNow,
                NormalizedY = 0,
                IsSlouching = false,
                IsAway = true,
                Confidence = 0
            };
        }
    }

    public class CameraCalibrationData
    {
        public double GoodPostureY { get; set; }
        public double BadPostureY { get; set; }
        public double NeutralY { get; set; }
        public double PostureRange { get; set; }
        public string? CameraID { get; set; }
        public bool IsValid => GoodPostureY != 0 && BadPostureY != 0 && PostureRange > 0;
    }

    public class CalibrationSample
    {
        public DateTime Timestamp { get; set; }
        public double NormalizedY { get; set; }
        public bool IsGoodPosture { get; set; }
    }

    public class SettingsProfile
    {
        public string Name { get; set; } = "Default";
        public double Intensity { get; set; } = 1.0;
        public double DeadZone { get; set; } = 0.03;
        public double WarningOnsetDelay { get; set; } = 0.0;
        public WarningMode WarningMode { get; set; } = WarningMode.Blur;
        public Color WarningColor { get; set; } = new Color { R = 255, G = 0, B = 0 };
        public DetectionMode DetectionMode { get; set; } = DetectionMode.Balanced;
        public int FrameRate => DetectionMode switch
        {
            DetectionMode.PowerSaving => 10,
            DetectionMode.HighPerformance => 30,
            _ => 15
        };
    }

    public class AppSettings
    {
        public bool IsEnabled { get; set; } = true;
        public bool IsCalibrated { get; set; } = false;
        public CameraCalibrationData? CameraCalibration { get; set; }
        public SettingsProfile? ActiveProfile { get; set; }
        public TrackingSource PreferredSource { get; set; } = TrackingSource.Camera;
        public TrackingMode TrackingMode { get; set; } = TrackingMode.CameraOnly;
        public KeyboardShortcut ToggleShortcut { get; set; } = KeyboardShortcut.DefaultShortcut;
        public bool BlurWhenAway { get; set; } = false;
        public bool ShowInTaskbar { get; set; } = false;
    }

    public class Color
    {
        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
        public byte A { get; set; } = 255;
    }

    public class KeyboardShortcut
    {
        public static KeyboardShortcut DefaultShortcut => new()
        {
            Key = System.Windows.Input.Key.D,
            Modifiers = ModifierKeys.Control | ModifierKeys.Shift
        };

        public System.Windows.Input.Key Key { get; set; }
        public ModifierKeys Modifiers { get; set; }
    }

    public class PostureUIState
    {
        public string StatusText { get; set; } = "Starting...";
        public MenuBarIcon Icon { get; set; } = MenuBarIcon.Good;
        public bool IsEnabled { get; set; } = true;
        public bool CanRecalibrate { get; set; } = true;

        public static PostureUIState Derive(
            AppState state,
            bool isCalibrated,
            bool isCurrentlyAway,
            bool isCurrentlySlouching,
            TrackingSource trackingSource,
            bool isOnFallback)
        {
            var uiState = new PostureUIState();

            uiState.IsEnabled = state != AppState.Disabled;
            uiState.CanRecalibrate = isCalibrated;

            switch (state)
            {
                case AppState.Disabled:
                    uiState.StatusText = "Disabled";
                    uiState.Icon = MenuBarIcon.Paused;
                    break;
                case AppState.Setup:
                    uiState.StatusText = "Setup Required";
                    uiState.Icon = MenuBarIcon.Calibrating;
                    break;
                case AppState.Calibrating:
                    uiState.StatusText = "Calibrating...";
                    uiState.Icon = MenuBarIcon.Calibrating;
                    break;
                case AppState.Monitoring:
                    if (isCurrentlyAway)
                    {
                        uiState.StatusText = "Away from desk";
                        uiState.Icon = MenuBarIcon.Away;
                    }
                    else if (isCurrentlySlouching)
                    {
                        uiState.StatusText = "Sit up straight!";
                        uiState.Icon = MenuBarIcon.Bad;
                    }
                    else
                    {
                        uiState.StatusText = "Monitoring posture";
                        uiState.Icon = MenuBarIcon.Good;
                    }
                    break;
                case AppState.Paused:
                    uiState.StatusText = "Paused";
                    uiState.Icon = MenuBarIcon.Paused;
                    break;
            }

            return uiState;
        }
    }

    public class PostureEngineResult
    {
        public bool IsSlouching { get; set; }
        public bool IsAway { get; set; }
        public double Intensity { get; set; }
        public double Confidence { get; set; }
    }
}
