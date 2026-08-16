using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using Dorso.Core;
using Dorso.Services;
using Microsoft.Extensions.Logging;

namespace Dorso.UI
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsManager _settingsManager;
        private readonly CameraPostureDetector _cameraDetector;

        public event EventHandler? OnSettingsChanged;

        public SettingsWindow(SettingsManager settingsManager, CameraPostureDetector cameraDetector)
        {
            InitializeComponent();

            _settingsManager = settingsManager;
            _cameraDetector = cameraDetector;

            LoadCurrentSettings();
            SetupEventHandlers();
            PopulateCameras();
        }

        private ILogger Logger => App.Logger ?? throw new InvalidOperationException("App.Logger not initialized");

        private void LoadCurrentSettings()
        {
            try
            {
                var settings = _settingsManager.LoadSettings();

                EnableCheckbox.IsChecked = settings.IsEnabled;
                ShowInTaskbarCheckbox.IsChecked = settings.ShowInTaskbar;
                BlurWhenAwayCheckbox.IsChecked = settings.BlurWhenAway;
                EnableHotkeyCheckbox.IsChecked = true; // Always enabled by default

                IntensitySlider.Value = settings.ActiveProfile?.Intensity ?? 1.0;
                DeadZoneSlider.Value = settings.ActiveProfile?.DeadZone ?? 0.03;
                WarningDelaySlider.Value = settings.ActiveProfile?.WarningOnsetDelay ?? 0;

                UpdateSliderLabels();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error loading settings into UI");
            }
        }

        private void SetupEventHandlers()
        {
            IntensitySlider.ValueChanged += (s, e) => UpdateSliderLabels();
            DeadZoneSlider.ValueChanged += (s, e) => UpdateSliderLabels();
            WarningDelaySlider.ValueChanged += (s, e) => UpdateSliderLabels();
        }

        private void UpdateSliderLabels()
        {
            IntensityValueText.Text = IntensitySlider.Value.ToString("F1");
            DeadZoneValueText.Text = DeadZoneSlider.Value.ToString("F2");
            WarningDelayValueText.Text = $"{WarningDelaySlider.Value:F1}s";
        }

        private void PopulateCameras()
        {
            try
            {
                var cameras = _cameraDetector.GetAvailableCameras();
                CameraComboBox.Items.Clear();

                foreach (var camera in cameras)
                {
                    CameraComboBox.Items.Add(camera);
                }

                if (CameraComboBox.Items.Count > 0)
                {
                    CameraComboBox.SelectedIndex = 0;
                }
                else
                {
                    CameraComboBox.Items.Add("No cameras found");
                    CameraComboBox.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error populating camera list");
            }
        }

        private void RefreshCameras_Click(object sender, RoutedEventArgs e)
        {
            PopulateCameras();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 先加载当前设置，保留校准数据等字段
                var existingSettings = _settingsManager.LoadSettings();

                var settings = new AppSettings
                {
                    IsEnabled = EnableCheckbox.IsChecked == true,
                    IsCalibrated = existingSettings.IsCalibrated,
                    CameraCalibration = existingSettings.CameraCalibration,
                    ShowInTaskbar = ShowInTaskbarCheckbox.IsChecked == true,
                    BlurWhenAway = BlurWhenAwayCheckbox.IsChecked == true,
                    PreferredSource = existingSettings.PreferredSource,
                    TrackingMode = existingSettings.TrackingMode,
                    ActiveProfile = new SettingsProfile
                    {
                        Name = "Custom",
                        Intensity = IntensitySlider.Value,
                        DeadZone = DeadZoneSlider.Value,
                        WarningOnsetDelay = WarningDelaySlider.Value,
                        WarningMode = GetSelectedWarningMode(),
                        DetectionMode = GetSelectedDetectionMode(),
                        WarningColor = GetSelectedColor()
                    },
                    ToggleShortcut = new KeyboardShortcut
                    {
                        Modifiers = GetSelectedModifiers(),
                        Key = GetSelectedKey()
                    }
                };

                _settingsManager.SaveSettings(settings);
                
                Logger.LogInformation("Settings saved successfully");
                OnSettingsChanged?.Invoke(this, EventArgs.Empty);

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Error saving settings");
                System.Windows.MessageBox.Show(
                    this,
                    $"Failed to save settings: {ex.Message}",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private WarningMode GetSelectedWarningMode()
        {
            if (WarningModeComboBox.SelectedIndex == 1)
            {
                return WarningMode.Overlay;
            }
            return WarningMode.Blur;
        }

        private DetectionMode GetSelectedDetectionMode()
        {
            return DetectionModeComboBox.SelectedIndex switch
            {
                1 => DetectionMode.PowerSaving,
                2 => DetectionMode.HighPerformance,
                _ => DetectionMode.Balanced
            };
        }

        private Dorso.Core.Color GetSelectedColor()
        {
            if (OrangeColorRadio.IsChecked == true)
            {
                return new Dorso.Core.Color { R = 255, G = 165, B = 0 };
            }
            else if (BlueColorRadio.IsChecked == true)
            {
                return new Dorso.Core.Color { R = 0, G = 0, B = 255 };
            }

            return new Dorso.Core.Color { R = 255, G = 0, B = 0 };
        }

        private ModifierKeys GetSelectedModifiers()
        {
            var modifiers = ModifierKeys.None;
            if (CtrlCheckbox.IsChecked == true) modifiers |= ModifierKeys.Control;
            if (ShiftCheckbox.IsChecked == true) modifiers |= ModifierKeys.Shift;
            if (AltCheckbox.IsChecked == true) modifiers |= ModifierKeys.Alt;
            return modifiers;
        }

        private Key GetSelectedKey()
        {
            if (!string.IsNullOrEmpty(KeyTextbox.Text) && KeyTextbox.Text.Length == 1)
            {
                var keyChar = char.ToUpper(KeyTextbox.Text[0]);
                try
                {
                    return (Key)Enum.Parse(typeof(Key), keyChar.ToString());
                }
                catch
                {
                    // 解析失败使用默认值
                }
            }
            return Key.D;
        }
    }
}
